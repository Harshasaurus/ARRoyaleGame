using System.Diagnostics;
using Debug = UnityEngine.Debug;

namespace Lanefront.Core
{
    /// <summary>Tagged logging utility with runtime toggle support.</summary>
    public static class Log
    {
        /// <summary>Controls whether informational logs are emitted.</summary>
        public static bool Enabled { get; set; } = true;

        /// <summary>Writes a tagged informational message in editor or development builds.</summary>
        [Conditional("UNITY_EDITOR"), Conditional("DEVELOPMENT_BUILD")]
        public static void Info(string tag, string message)
        {
            if (Enabled)
            {
                Debug.Log($"[{tag}] {message}");
            }
        }

        /// <summary>Writes a tagged warning message.</summary>
        public static void Warn(string tag, string message)
        {
            if (Enabled)
            {
                Debug.LogWarning($"[{tag}] {message}");
            }
        }

        /// <summary>Writes a tagged error message.</summary>
        public static void Error(string tag, string message)
        {
            Debug.LogError($"[{tag}] {message}");
        }
    }
}
