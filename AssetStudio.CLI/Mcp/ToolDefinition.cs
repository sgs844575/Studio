using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Newtonsoft.Json.Linq;

namespace AssetStudio.CLI.Mcp
{
    //Thrown by tools for errors the caller can fix (a bad argument, an unknown id, ...). The message becomes a tool error
    internal sealed class ToolException : Exception
    {
        public ToolException(string message) : base(message) { }
    }

    //Typed access to the JSON arguments of a tool call. Numbers and booleans are also accepted as strings
    internal sealed class ToolArgs
    {
        readonly JObject obj;

        public ToolArgs(JObject obj) => this.obj = obj ?? new JObject();

        public bool Has(string name) => obj.TryGetValue(name, out var value) && value.Type != JTokenType.Null;

        //Throws when an argument isn't one of the tool's, so a misspelt filter doesn't pass unnoticed
        public void CheckUnknown(IEnumerable<string> known)
        {
            var unknown = obj.Properties().Select(x => x.Name).Where(x => !known.Contains(x, StringComparer.Ordinal)).ToArray();
            if (unknown.Length > 0)
                throw new ToolException($"Unknown argument(s): {string.Join(", ", unknown)}. The arguments are: {string.Join(", ", known)}.");
        }

        public string GetString(string name)
        {
            if (!Has(name))
                return null;
            var value = obj[name];
            switch (value.Type)
            {
                case JTokenType.String:
                    return (string)value;
                case JTokenType.Integer:
                case JTokenType.Float:
                case JTokenType.Boolean:
                    return value.ToString();
                default:
                    throw new ToolException($"Argument '{name}' must be a string");
            }
        }

        public string GetRequiredString(string name)
        {
            var value = GetString(name);
            if (string.IsNullOrWhiteSpace(value))
                throw new ToolException($"Missing required argument '{name}'");
            return value;
        }

        public bool GetBool(string name, bool defaultValue)
        {
            if (!Has(name))
                return defaultValue;
            var value = obj[name];
            if (value.Type == JTokenType.Boolean)
                return (bool)value;
            if (value.Type == JTokenType.Integer)
                return (long)value != 0;

            var text = GetString(name).Trim();
            if (bool.TryParse(text, out var parsed))
                return parsed;
            if (text.Equals("1", StringComparison.OrdinalIgnoreCase) || text.Equals("yes", StringComparison.OrdinalIgnoreCase))
                return true;
            if (text.Equals("0", StringComparison.OrdinalIgnoreCase) || text.Equals("no", StringComparison.OrdinalIgnoreCase))
                return false;
            throw new ToolException($"Argument '{name}' must be a boolean");
        }

        public int GetInt(string name, int defaultValue, int? min = null, int? max = null) =>
            Has(name) ? ParseInt(obj[name], name, min, max) : defaultValue;

        public int GetRequiredInt(string name, int? min = null, int? max = null)
        {
            if (!Has(name))
                throw new ToolException($"Missing required argument '{name}'");
            return ParseInt(obj[name], name, min, max);
        }

        private static int ParseInt(JToken value, string name, int? min, int? max)
        {
            long number;
            if (value.Type == JTokenType.Integer)
                number = (long)value;
            else if (value.Type == JTokenType.Float)
                number = (long)(double)value;
            else if (!long.TryParse(value.ToString().Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                throw new ToolException($"Argument '{name}' must be an integer");

            var low = min ?? int.MinValue;
            var high = max ?? int.MaxValue;
            if (number < low || number > high)
                throw new ToolException($"Argument '{name}' is out of range: {number} (expected {low} to {high})");
            return (int)number;
        }

        //A single string is split on ';' and on new lines
        public string[] GetStringList(string name)
        {
            if (!Has(name))
                return Array.Empty<string>();
            var value = obj[name];
            if (value.Type == JTokenType.Array)
                return value.Select(x => x.ToString()).Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();

            var single = GetString(name);
            if (string.IsNullOrWhiteSpace(single))
                return Array.Empty<string>();
            return single.Split(new[] { ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToArray();
        }

        //A single number is accepted as a list of one
        public int[] GetIntList(string name)
        {
            if (!Has(name))
                return Array.Empty<int>();
            var value = obj[name];
            if (value.Type == JTokenType.Array)
                return value.Select((x, i) => ParseInt(x, $"{name}[{i}]", null, null)).ToArray();
            return new[] { ParseInt(value, name, null, null) };
        }
    }

    //The result of a tool call: Data is written as a compact JSON text before Text, Image is a PNG content block
    internal sealed class ToolResult
    {
        public JObject Data;
        public string Text;
        public byte[] Image;
        public bool IsError;

        //A structured result, the JSON is the text
        public static ToolResult Json(JToken data) => new ToolResult { Data = data as JObject, Text = data is JObject ? null : data.ToString(Newtonsoft.Json.Formatting.None) };

        public static ToolResult Json(JObject data, string text) => new ToolResult { Data = data, Text = text };

        public static ToolResult String(string text) => new ToolResult { Text = text };

        public static ToolResult Png(byte[] png, JObject data) => new ToolResult { Data = data, Image = png };

        public static ToolResult Error(string message) => new ToolResult { Text = message, IsError = true };
    }

    //Builds the JSON schema of a tool's arguments
    internal sealed class Schema
    {
        readonly JObject properties = new JObject();
        readonly JArray required = new JArray();

        Schema Add(string name, string type, string description, JObject extra)
        {
            var property = new JObject { ["type"] = type, ["description"] = description };
            if (extra != null)
                property.Merge(extra);
            properties[name] = property;
            return this;
        }

        public Schema Req(string name, string description)
        {
            required.Add(name);
            return Add(name, "string", description, null);
        }

        public Schema ReqInt(string name, string description, int? min = null, int? max = null)
        {
            required.Add(name);
            var extra = new JObject();
            if (min != null)
                extra["minimum"] = min;
            if (max != null)
                extra["maximum"] = max;
            return Add(name, "integer", description, extra);
        }

        public Schema Opt(string name, string description, string @default = null, string[] values = null)
        {
            var extra = new JObject();
            if (@default != null)
                extra["default"] = @default;
            if (values != null)
                extra["enum"] = new JArray(values);
            return Add(name, "string", description, extra);
        }

        public Schema Bool(string name, string description, bool @default)
        {
            var extra = new JObject { ["default"] = @default };
            return Add(name, "boolean", description, extra);
        }

        public Schema Int(string name, string description, int? @default, int? min = null, int? max = null)
        {
            var extra = new JObject();
            if (@default != null)
                extra["default"] = @default;
            if (min != null)
                extra["minimum"] = min;
            if (max != null)
                extra["maximum"] = max;
            return Add(name, "integer", description, extra);
        }

        public Schema StrArray(string name, string description) => Add(name, "array", description, new JObject { ["items"] = new JObject { ["type"] = "string" } });

        public Schema IntArray(string name, string description) => Add(name, "array", description, new JObject { ["items"] = new JObject { ["type"] = "integer" } });

        public JObject Build() => new JObject { ["type"] = "object", ["properties"] = properties, ["required"] = required, ["additionalProperties"] = false };
    }

    //A tool the MCP client can call
    internal sealed class ToolDefinition
    {
        public string Name { get; }
        public string Description { get; }
        public JObject InputSchema { get; }

        //For the tool annotations: ReadOnly is true when the tool neither loads files nor writes any,
        //OpenWorld is true when it works on paths outside of what the client passed in
        public bool ReadOnly { get; }
        public bool OpenWorld { get; }

        //The argument names of the schema
        public string[] ParameterNames { get; }

        public Func<ToolArgs, CancellationToken, ToolResult> Handler { get; }

        public ToolDefinition(string name, string description, bool readOnly, JObject inputSchema, Func<ToolArgs, CancellationToken, ToolResult> handler, bool openWorld = false)
        {
            Name = name;
            Description = description;
            ReadOnly = readOnly;
            OpenWorld = openWorld;
            InputSchema = inputSchema;
            ParameterNames = ((JObject)inputSchema["properties"]).Properties().Select(x => x.Name).ToArray();
            Handler = handler;
        }
    }
}
