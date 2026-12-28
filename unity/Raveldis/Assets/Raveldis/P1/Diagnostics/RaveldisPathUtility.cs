using System;
using System.IO;
using UnityEngine;

namespace Raveldis.P1.Diagnostics
{
    public static class RaveldisPathUtility
    {
        public static string GetLocalOutputPath(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                throw new ArgumentException("A relative output path is required.", nameof(relativePath));

            string root = Path.GetFullPath(Path.Combine(Application.persistentDataPath, "Raveldis"));
            string normalizedRelativePath = relativePath
                .Replace('\\', Path.DirectorySeparatorChar)
                .Replace('/', Path.DirectorySeparatorChar);
            string fullPath = Path.GetFullPath(Path.Combine(root, normalizedRelativePath));
            string rootPrefix = root + Path.DirectorySeparatorChar;
            StringComparison comparison = Path.DirectorySeparatorChar == '\\'
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

            if (!fullPath.StartsWith(rootPrefix, comparison))
                throw new ArgumentException("Output paths must stay inside the Raveldis data directory.", nameof(relativePath));

            string directory = Path.GetDirectoryName(fullPath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            return fullPath;
        }
    }
}
