using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace AssetStudio.CLI.Mcp
{
    //The Logger sink of the MCP server. stdout carries the protocol, so the lines go to stderr and the
    //warnings and errors of the current tool call are kept to be returned with its result.
    internal sealed class McpLogger : ILogger
    {
        const int MaxLines = 40;
        const int MaxLineLength = 800;

        readonly object sync = new object();
        readonly List<(LoggerEvent, string)> lines = new List<(LoggerEvent, string)>();
        int dropped;

        public void Log(LoggerEvent loggerEvent, string message)
        {
            lock (sync)
            {
                if (lines.Count < MaxLines * 2)
                    lines.Add((loggerEvent, message));
                else
                    dropped++;
            }
            Console.Error.WriteLine($"[{loggerEvent}] {message}");
        }

        //Starts a new tool call, the lines of the previous one are dropped
        public void Begin()
        {
            lock (sync)
            {
                lines.Clear();
                dropped = 0;
            }
        }

        //The warnings and errors logged since Begin, null when there are none
        public JObject Capture()
        {
            lock (sync)
            {
                var warnings = LinesOf(LoggerEvent.Warning);
                var errors = LinesOf(LoggerEvent.Error);
                if (warnings.Count == 0 && errors.Count == 0 && dropped == 0)
                    return null;

                var result = new JObject();
                if (warnings.Count > 0)
                    result["warnings"] = warnings;
                if (errors.Count > 0)
                    result["errors"] = errors;
                if (dropped > 0)
                    result["logsDropped"] = dropped;
                return result;
            }
        }

        JArray LinesOf(LoggerEvent loggerEvent)
        {
            var array = new JArray();
            foreach (var (level, message) in lines.Where(x => x.Item1 == loggerEvent).Take(MaxLines))
            {
                array.Add(message.Length > MaxLineLength ? message.Substring(0, MaxLineLength) + "..." : message);
            }
            return array;
        }
    }
}
