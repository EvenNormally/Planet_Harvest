using System;
using System.Net.Sockets;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
using System.Runtime.InteropServices;
#endif

namespace PlanetHarvest.Net
{
    /// <summary>
    /// Crew sockets stay private to this process. On Windows a socket handle is inheritable by default; a child process
    /// started while it is open (the editor's shader compiler and import workers) keeps the socket alive, so a closed
    /// host would still accept connections and its port stay taken until that child exits.
    /// </summary>
    internal static class SocketHandles
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        private const uint HandleFlagInherit = 1;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetHandleInformation(IntPtr handle, uint mask, uint flags);
#endif

        public static void KeepPrivate(Socket socket)
        {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
            if (socket == null) return;
            try { SetHandleInformation(socket.Handle, HandleFlagInherit, 0); }
            catch (Exception) { /* not fatal: only the handle inheritance stays as it was */ }
#endif
        }
    }
}
