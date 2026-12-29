using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AssetStudio.CLI.Mcp
{
    //The settings of the MCP server. The plugin passes them as environment variables, so the server can be
    //configured without changing its command line.
    internal sealed class McpOptions
    {
        public bool NoExport;
        public string OutDir;
        public string LogFilePath;

        public static McpOptions FromEnvironment()
        {
            var options = new McpOptions();
            if (GetSetting("NO_EXPORT") is string noExport)
                options.NoExport = noExport == "1" || (bool.TryParse(noExport, out var parsed) && parsed);
            if (GetSetting("OUT_DIR") is string outDir)
                options.OutDir = Path.GetFullPath(outDir);
            if (GetSetting("LOG") is string log)
                options.LogFilePath = Path.GetFullPath(log);
            return options;

            static string GetSetting(string name)
            {
                var text = Environment.GetEnvironmentVariable("STUDIO_MCP_" + name);
                return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
            }
        }

        //The output folder of export_assets: an absolute path is taken as it is, a relative one hangs under
        //out_dir, or under the working directory when out_dir isn't set
        public string ResolveOutputDir(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                throw new ToolException("Missing required argument 'output_dir'");
            return Path.GetFullPath(path, OutDir ?? Environment.CurrentDirectory);
        }
    }

    //A Model Context Protocol server over stdio (https://modelcontextprotocol.io): JSON-RPC 2.0 with one
    //JSON message per line. Only stdout carries protocol data, diagnostics go to stderr. The tool calls run
    //one at a time, the state they work on (the AssetsManager, TypeFlags, the keys) is static.
    internal sealed class McpServer : IDisposable
    {
        const string ServerName = "AssetStudio.CLI";

        //Newest first
        static readonly string[] SupportedProtocolVersions = { "2025-11-25", "2025-06-18", "2025-03-26", "2024-11-05" };

        const string Instructions =
            "Headless Studio (an AssetStudio fork) over Unity game files. " +
            "1) list_games returns the presets. 2) load_assets(path, game) loads a file or a folder and returns the counts by type. " +
            "3) list_assets filters the loaded assets by types, name and container regex and returns their ids. " +
            "4) read_asset(id) reads one inline: an image for textures and sprites, the converted text for text assets, shaders, MonoBehaviours and materials, JSON otherwise. " +
            "5) export_assets(ids or the same filters, output_dir) writes the converted files. " +
            "There is one session at a time, load_assets replaces it. " +
            "\"Game type mismatch\" in the errors means the preset doesn't fit the files: load_assets again with the right game. " +
            "MonoBehaviours without a TypeTree need their DummyDlls through load_assets dummy_dlls.";

        const int ErrorParse = -32700;
        const int ErrorInvalidRequest = -32600;
        const int ErrorMethodNotFound = -32601;
        const int ErrorInvalidParams = -32602;
        const int ErrorInternal = -32603;
        const int ErrorServerNotInitialized = -32002;
        const int ErrorCancelled = -32800;

        readonly McpOptions options;
        readonly StudioSession session;
        readonly McpLogger logger;
        readonly ToolDefinition[] tools;
        readonly TextReader stdin;
        readonly TextWriter stdout;
        readonly object writeSync = new object();
        readonly SemaphoreSlim toolCalls = new SemaphoreSlim(1, 1);
        readonly Dictionary<string, CancellationTokenSource> inFlight = new Dictionary<string, CancellationTokenSource>(StringComparer.Ordinal);
        readonly object inFlightSync = new object();
        StreamWriter logFile;
        bool initializeReceived;
        Task runningCall = Task.CompletedTask;

        //The entry point of the "mcp" command, returns the exit code
        public static int Run()
        {
            var options = McpOptions.FromEnvironment();
            var utf8 = new UTF8Encoding(false);
            try
            {
                Console.OutputEncoding = utf8;
            }
            catch
            {
                //There's no console
            }
            try
            {
                //stdout belongs to the protocol: whatever else writes to the console goes to stderr
                Console.SetOut(new StreamWriter(Console.OpenStandardError(), utf8) { AutoFlush = true });
            }
            catch
            {
            }
            try
            {
                //The protocol is UTF-8 without a BOM, so the raw streams are used
                using var stdin = new StreamReader(Console.OpenStandardInput(), utf8);
                using var stdout = new StreamWriter(Console.OpenStandardOutput(), utf8) { AutoFlush = false };
                using var server = new McpServer(options, stdin, stdout);
                return server.RunAsync().GetAwaiter().GetResult();
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("[MCP] Fatal error: " + e);
                return 1;
            }
        }

        McpServer(McpOptions options, TextReader stdin, TextWriter stdout)
        {
            this.options = options;
            this.stdin = stdin;
            this.stdout = stdout;
            logger = new McpLogger();
            Logger.Default = logger;
            Logger.Flags = LoggerEvent.Warning | LoggerEvent.Error;
            Logger.Silent = false;
            session = new StudioSession(logger);
            tools = StudioTools.Create(session, options);
        }

        void Log(string message)
        {
            try
            {
                Console.Error.WriteLine("[MCP] " + message);
                if (logFile != null)
                {
                    logFile.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {message}");
                    logFile.Flush();
                }
            }
            catch
            {
            }
        }

        void OpenLogFile()
        {
            if (string.IsNullOrWhiteSpace(options.LogFilePath))
                return;
            try
            {
                var dir = Path.GetDirectoryName(options.LogFilePath);
                if (!string.IsNullOrEmpty(dir))
                    Directory.CreateDirectory(dir);
                logFile = new StreamWriter(options.LogFilePath, append: true, Encoding.UTF8) { AutoFlush = true };
                logFile.WriteLine($"==== {DateTime.Now:yyyy-MM-dd HH:mm:ss} ====");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[MCP] Can't write the log file: " + ex.Message);
            }
        }

        public async Task<int> RunAsync()
        {
            OpenLogFile();
            try
            {
                Log($"{tools.Length} tools, export {(options.NoExport ? "disabled" : "enabled")}, out dir {options.OutDir ?? "(the working directory)"}");

                string line;
                while ((line = await stdin.ReadLineAsync().ConfigureAwait(false)) is not null)
                {
                    if (line.Length == 0)
                        continue;
                    JToken message;
                    try
                    {
                        message = JToken.Parse(line);
                    }
                    catch (JsonException ex)
                    {
                        WriteError(null, ErrorParse, "Invalid JSON: " + ex.Message);
                        continue;
                    }

                    if (message is JArray batch)
                    {
                        //JSON-RPC batches were removed from the newer protocol versions. They're
                        //accepted, but every message gets its own response
                        foreach (var element in batch)
                        {
                            if (element is JObject elementObject)
                                HandleMessage(elementObject);
                            else
                                WriteError(null, ErrorInvalidRequest, "Each message must be a JSON object");
                        }
                        continue;
                    }

                    if (message is JObject obj)
                        HandleMessage(obj);
                    else
                        WriteError(null, ErrorInvalidRequest, "Each message must be a JSON object");
                }
            }
            catch (Exception ex)
            {
                Log("Fatal error: " + ex);
                return 1;
            }
            finally
            {
                //The client closed stdin: stop the call that is running and release the files
                CancelInFlight();
                try
                {
                    await runningCall.ConfigureAwait(false);
                }
                catch
                {
                }
                try
                {
                    session.Unload();
                }
                catch (Exception ex)
                {
                    Log("Unload failed: " + ex.Message);
                }
                logFile?.Dispose();
            }
            return 0;
        }

        //Handles one request or notification
        void HandleMessage(JObject message)
        {
            var method = (message["method"] as JValue)?.Value as string;
            if (method == null)
            {
                //A response to a request we never sent, or garbage. Nothing to do
                return;
            }
            var id = message["id"];
            var isNotification = id == null || id.Type == JTokenType.Null;
            var parameters = message["params"] as JObject;

            if (isNotification)
            {
                switch (method)
                {
                    case "notifications/cancelled":
                        var requestId = parameters?["requestId"];
                        if (requestId != null && TryGetInFlight(requestId.ToString(Formatting.None), out var cts))
                        {
                            cts.Cancel();
                            Log($"Cancelled request {requestId}");
                        }
                        break;
                    case "notifications/initialized":
                        //Nothing to do, the client is ready to send requests
                        break;
                }
                return;
            }

            switch (method)
            {
                case "initialize":
                    var requested = (parameters?["protocolVersion"] as JValue)?.Value as string;
                    var capabilities = new JObject { ["tools"] = new JObject() };
                    var serverInfo = new JObject { ["name"] = ServerName, ["version"] = typeof(McpServer).Assembly.GetName().Version?.ToString(3) ?? "0.0" };
                    WriteResult(id, new JObject
                    {
                        ["protocolVersion"] = SupportedProtocolVersions.Contains(requested) ? requested : SupportedProtocolVersions[0],
                        ["capabilities"] = capabilities,
                        ["serverInfo"] = serverInfo,
                        ["instructions"] = Instructions
                    });
                    initializeReceived = true;
                    return;

                case "ping":
                    WriteResult(id, new JObject());
                    return;

                case "tools/list":
                    if (CheckInitialized(id))
                        WriteResult(id, CreateToolsList());
                    return;

                case "tools/call":
                    if (CheckInitialized(id))
                        runningCall = HandleToolCall(id, parameters);
                    return;

                case "resources/list":
                    WriteResult(id, new JObject { ["resources"] = new JArray() });
                    return;

                case "resources/templates/list":
                    WriteResult(id, new JObject { ["resourceTemplates"] = new JArray() });
                    return;

                case "prompts/list":
                    WriteResult(id, new JObject { ["prompts"] = new JArray() });
                    return;

                case "logging/setLevel":
                    //The levels of the assets' Logger are fixed to warnings and errors
                    WriteResult(id, new JObject());
                    return;

                default:
                    if (method.StartsWith("notifications/", StringComparison.Ordinal) || method.StartsWith("roots/", StringComparison.Ordinal))
                        return;
                    WriteError(id, ErrorMethodNotFound, $"Method not found: {method}");
                    return;
            }
        }

        JObject CreateToolsList()
        {
            var array = new JArray();
            foreach (var tool in tools)
            {
                array.Add(new JObject
                {
                    ["name"] = tool.Name,
                    ["description"] = tool.Description,
                    ["inputSchema"] = tool.InputSchema,
                    //Tool annotations tell the client which tools are safe to call without asking
                    ["annotations"] = new JObject
                    {
                        ["readOnlyHint"] = tool.ReadOnly,
                        ["destructiveHint"] = false,
                        ["idempotentHint"] = false,
                        ["openWorldHint"] = tool.OpenWorld
                    }
                });
            }
            return new JObject { ["tools"] = array };
        }

        //Returns false, and writes an error, if the client didn't send "initialize"
        bool CheckInitialized(JToken id)
        {
            if (initializeReceived)
                return true;
            WriteError(id, ErrorServerNotInitialized, "Server not initialized: send the initialize request first");
            return false;
        }

        async Task HandleToolCall(JToken id, JObject parameters)
        {
            var name = (parameters?["name"] as JValue)?.Value as string;
            if (name == null)
            {
                WriteError(id, ErrorInvalidParams, "Missing tool name");
                return;
            }
            var tool = tools.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.Ordinal)) ??
                tools.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.OrdinalIgnoreCase));
            if (tool == null)
            {
                WriteError(id, ErrorInvalidParams, $"Unknown tool: {name}. Call tools/list to get the tool names");
                return;
            }

            var arguments = parameters?["arguments"] as JObject ?? new JObject();
            var idKey = id.ToString(Formatting.None);
            var cts = new CancellationTokenSource();
            lock (inFlightSync)
                inFlight[idKey] = cts;
            var stopwatch = Stopwatch.StartNew();
            try
            {
                //One call at a time, the state they work on is static
                await toolCalls.WaitAsync(cts.Token).ConfigureAwait(false);
                try
                {
                    logger.Begin();
                    var toolArgs = new ToolArgs(arguments);
                    toolArgs.CheckUnknown(tool.ParameterNames);
                    var result = await Task.Run(() => tool.Handler(toolArgs, cts.Token)).ConfigureAwait(false);
                    WriteResult(id, CreateCallResult(result));
                    Log($"{name} ({stopwatch.ElapsedMilliseconds} ms){(result.IsError ? " failed" : string.Empty)}");
                }
                finally
                {
                    toolCalls.Release();
                }
            }
            catch (OperationCanceledException)
            {
                WriteError(id, ErrorCancelled, "The request was cancelled");
            }
            catch (ToolException ex)
            {
                WriteToolError(id, "Error: " + ex.Message);
                Log($"{name} failed: {ex.Message}");
            }
            catch (Exception ex)
            {
                //Unexpected errors are returned to the model too, it can often fix its input
                WriteToolError(id, "Error: " + ex.Message + "\n(" + ex.GetType().Name + ")");
                Log($"{name} failed: {ex}");
            }
            finally
            {
                lock (inFlightSync)
                    inFlight.Remove(idKey);
            }
        }

        JObject CreateCallResult(ToolResult result)
        {
            var content = new JArray();
            if (result.Data != null)
                content.Add(Text(result.Data.ToString(Formatting.None)));
            if (result.Image != null)
                content.Add(new JObject { ["type"] = "image", ["data"] = Convert.ToBase64String(result.Image), ["mimeType"] = "image/png" });
            if (result.Text != null)
                content.Add(Text(result.Text));
            var logs = logger.Capture();
            if (logs != null)
                content.Add(Text(logs.ToString(Formatting.None)));
            if (content.Count == 0)
                content.Add(Text("{}"));
            return new JObject { ["content"] = content, ["isError"] = result.IsError };

            static JObject Text(string text) => new JObject { ["type"] = "text", ["text"] = text };
        }

        void WriteToolError(JToken id, string message)
        {
            var content = new JArray(Text(message));
            var logs = logger.Capture();
            if (logs != null)
                content.Add(Text(logs.ToString(Formatting.None)));
            WriteResult(id, new JObject { ["content"] = content, ["isError"] = true });

            static JObject Text(string text) => new JObject { ["type"] = "text", ["text"] = text };
        }

        //The cancellation source of a running call. It isn't disposed: the token stays usable after the call ends
        bool TryGetInFlight(string idKey, out CancellationTokenSource cts)
        {
            lock (inFlightSync)
                return inFlight.TryGetValue(idKey, out cts);
        }

        void CancelInFlight()
        {
            CancellationTokenSource[] pending;
            lock (inFlightSync)
                pending = inFlight.Values.ToArray();
            foreach (var cts in pending)
                cts.Cancel();
        }

        void WriteResult(JToken id, JToken result) => Write(new JObject { ["jsonrpc"] = "2.0", ["id"] = id, ["result"] = result });

        void WriteError(JToken id, int code, string message) =>
            Write(new JObject { ["jsonrpc"] = "2.0", ["id"] = id ?? JValue.CreateNull(), ["error"] = new JObject { ["code"] = code, ["message"] = message } });

        void Write(JObject response)
        {
            var json = response.ToString(Formatting.None);
            lock (writeSync)
            {
                stdout.WriteLine(json);
                stdout.Flush();
            }
        }

        public void Dispose() => toolCalls.Dispose();
    }
}
