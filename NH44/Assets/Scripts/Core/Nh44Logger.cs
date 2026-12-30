using System;
using UnityEngine;

namespace NH44.Core
{
    public enum LogSeverity
    {
        Trace = 0,
        Info = 1,
        Warning = 2,
        Error = 3
    }

    /// <summary>
    /// Structured logger with severity, subsystem, timestamp, entity ID, and context.
    /// Trace/Info logs are stripped in non-development release builds to avoid overhead.
    /// </summary>
    public static class Nh44Logger
    {
        public static LogSeverity MinimumLevel { get; set; } = LogSeverity.Info;

        public static void Info(string subsystem, string message, string entityId = null, string context = null)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (MinimumLevel <= LogSeverity.Info)
                Debug.Log(Format(LogSeverity.Info, subsystem, message, entityId, context));
#endif
        }

        public static void Warn(string subsystem, string message, string entityId = null, string context = null)
        {
            if (MinimumLevel <= LogSeverity.Warning)
                Debug.LogWarning(Format(LogSeverity.Warning, subsystem, message, entityId, context));
        }

        public static void Error(string subsystem, string message, string entityId = null, string context = null)
        {
            Debug.LogError(Format(LogSeverity.Error, subsystem, message, entityId, context));
        }

        public static string Format(LogSeverity severity, string subsystem, string message, string entityId = null, string context = null)
        {
            string ts = DateTime.UtcNow.ToString("O");
            string ent = string.IsNullOrEmpty(entityId) ? "" : $" entity={entityId}";
            string ctx = string.IsNullOrEmpty(context) ? "" : $" ctx=\"{context}\"";
            return $"[NH44][{ts}][{severity}][{subsystem}]{ent} {message}{ctx}";
        }
    }
}
