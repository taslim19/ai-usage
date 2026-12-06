using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AIMeter
{
    /// <summary>
    /// Accounts kept as sibling folders in the user's profile ("~\.claude-work", "~\.codex-work"). A tool that reads
    /// its home from an environment variable can hold several sign-ins that way: each folder holding the tool's own
    /// sign-in file becomes a card of its own, and the first account stays where the tool installs it by default.
    /// </summary>
    internal static class Accounts
    {
        /// <summary>A name that can follow the dot prefix: 1 to 24 letters, digits, '-' or '_', not starting with '-'.</summary>
        internal static bool ValidName(string name)
        {
            string n = (name ?? "").Trim();
            if (n.Length < 1 || n.Length > 24 || n[0] == '-') return false;
            foreach (char c in n)
                if (!(char.IsLetterOrDigit(c) || c == '-' || c == '_')) return false;
            return true;
        }

        /// <summary>The folder of an account: home "C:\Users\me", prefix ".claude-", name "Work" gives ".claude-work".</summary>
        internal static string Folder(string home, string prefix, string name)
        {
            return Path.Combine(home, prefix + (name ?? "").Trim().ToLowerInvariant());
        }

        /// <summary>The accounts signed in beside the default home, in folder order: the suffix of each folder holding the marker.</summary>
        internal static List<string> Names(string home, string prefix, string marker)
        {
            var names = new List<string>();
            foreach (string dir in Directories(home, prefix))
            {
                string name = Path.GetFileName(dir).Substring(prefix.Length);
                if (!ValidName(name)) continue;
                if (!File.Exists(Path.Combine(dir, marker))) continue;
                names.Add(name);
            }
            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        /// <summary>The first free name: "work", then "work2", "work3"…</summary>
        internal static string Suggest(string home, string prefix)
        {
            if (!Directory.Exists(Folder(home, prefix, "work"))) return "work";
            for (int i = 2; i < 1000; i++)
                if (!Directory.Exists(Folder(home, prefix, "work" + i))) return "work" + i;
            return "work";
        }

        /// <summary>The folders under the profile carrying the prefix; a profile that cannot be read has no accounts.</summary>
        private static IEnumerable<string> Directories(string home, string prefix)
        {
            string[] dirs;
            try { dirs = Directory.GetDirectories(home, prefix + "*"); }
            catch (IOException) { return new string[0]; }
            catch (UnauthorizedAccessException) { return new string[0]; }
            catch (ArgumentException) { return new string[0]; }
            return dirs.OrderBy(d => d, StringComparer.OrdinalIgnoreCase);
        }
    }
}
