using System;
using System.IO;

namespace PlanetHarvest.Core
{
    /// <summary>
    /// B-19: a failure whose reason the player sees. Carries a localization key; the message stays German for the log
    /// (exceptions are developer text, never UI text).
    /// </summary>
    public sealed class LocalizedException : Exception
    {
        public string Key { get; }

        public LocalizedException(string key, string logMessage = null) : base(logMessage ?? key) => Key = key;
    }

    /// <summary>
    /// B-19: maps any exception of saving, loading or the crew link to a localized reason key (pure). The exception
    /// message itself never reaches the UI; the caller logs it.
    /// </summary>
    public static class LoadErrorText
    {
        public enum Context { Load, Save, Network }

        /// <summary>Every reason key this mapping can return (both languages must have them).</summary>
        public static readonly string[] Keys =
        {
            "save.invalid", "save.missing", "save.unreadable", "save.writeFailed", "save.unknown",
            "save.newer", "save.mismatch", "save.otherBase", "save.oreLayout", "save.prototypeWorld", "net.invalid", "net.failed",
        };

        public static string KeyFor(Exception error, Context context)
        {
            switch (error)
            {
                case null: return "save.unknown";
                case LocalizedException localized: return localized.Key;
                case FileNotFoundException _:
                case DirectoryNotFoundException _:
                    return context == Context.Network ? "net.failed" : "save.missing";
                case InvalidDataException _:
                case FormatException _:
                case ArgumentException _:
                    return context == Context.Network ? "net.invalid" : "save.invalid";
                case UnauthorizedAccessException _:
                case IOException _:
                    return context switch
                    {
                        Context.Save => "save.writeFailed",
                        Context.Network => "net.failed",
                        _ => "save.unreadable",
                    };
                case System.Net.Sockets.SocketException _:
                case ObjectDisposedException _:
                    return "net.failed";
                default: return context == Context.Network ? "net.failed" : "save.unknown";
            }
        }
    }
}
