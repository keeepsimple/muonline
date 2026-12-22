using System;
using System.Collections.Generic;
using System.IO;

namespace Client.Main.Content
{
    /// <summary>
    /// Data files bundled with the client (Assets/CustomItems), laid out like the game's Data folder.
    /// They are copied next to the executable (or found in the repository layout) and used when the
    /// configured game data folder doesn't contain the file. Files are opened directly from disk.
    /// </summary>
    internal static class BundledDataResources
    {
        private static readonly Lazy<Dictionary<string, string>> s_files = new(BuildIndex);

        public static bool TryGetResourceName(string relativePath, out string resourceName)
        {
            resourceName = null;
            if (string.IsNullOrWhiteSpace(relativePath))
                return false;

            string key = NormalizePath(relativePath);
            if (!s_files.Value.ContainsKey(key))
                return false;

            resourceName = key;
            return true;
        }

        public static Stream Open(string resourceName)
        {
            if (string.IsNullOrWhiteSpace(resourceName))
                return null;

            if (!s_files.Value.TryGetValue(NormalizePath(resourceName), out string fullPath))
                return null;

            return File.OpenRead(fullPath);
        }

        public static string NormalizePath(string path) =>
            string.IsNullOrWhiteSpace(path)
                ? string.Empty
                : path.Trim().TrimStart('/', '\\').Replace('\\', '/').ToLowerInvariant();

        private static Dictionary<string, string> BuildIndex()
        {
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string root = FindRoot();
            if (root == null)
                return files;

            foreach (string path in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(root, path).Replace('\\', '/');
                files[NormalizePath(relative)] = path;
            }

            return files;
        }

        private static string FindRoot()
        {
            foreach (string candidate in EnumerateRootCandidates())
            {
                if (Directory.Exists(candidate))
                    return candidate;
            }

            return null;
        }

        private static IEnumerable<string> EnumerateRootCandidates()
        {
            string baseDir = AppContext.BaseDirectory;
            yield return Path.Combine(baseDir, "Assets", "CustomItems");
            yield return Path.Combine(baseDir, "CustomItems");

            string dir = baseDir;
            for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
            {
                yield return Path.Combine(dir, "Assets", "CustomItems");
                yield return Path.Combine(dir, "Client.Main", "Assets", "CustomItems");
                dir = Path.GetDirectoryName(dir);
            }

            string assemblyDir = Path.GetDirectoryName(typeof(BundledDataResources).Assembly.Location);
            if (!string.IsNullOrEmpty(assemblyDir) && !string.Equals(assemblyDir, baseDir, StringComparison.OrdinalIgnoreCase))
            {
                yield return Path.Combine(assemblyDir, "Assets", "CustomItems");
                yield return Path.Combine(assemblyDir, "CustomItems");

                dir = assemblyDir;
                for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
                {
                    yield return Path.Combine(dir, "Assets", "CustomItems");
                    yield return Path.Combine(dir, "Client.Main", "Assets", "CustomItems");
                    dir = Path.GetDirectoryName(dir);
                }
            }
        }
    }
}
