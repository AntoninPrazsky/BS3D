using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace BS3D.Tools.IlDiff
{
    /// <summary>
    /// <b>Is a refactor a refactor?</b> (#1320) Compares two builds of an assembly and answers SAME when no method body,
    /// field, signature, attribute or resource differs in anything but what a move of code between files changes (see
    /// <see cref="IlDump"/>). It is the evidence #1311's moves rest on: identical IL in a library every executable runs
    /// answers a capture and a benchmark for every scene, tier and level at once.
    /// <para>
    /// <b>What it cannot answer</b>: anything that is not compiled C#. A shader is answered by its compiled bytes and
    /// content by its <c>.xnb</c>. A DIFFERENT is a list of what to read, not a verdict: a change that was meant (a
    /// method extracted on purpose) shows up as exactly the entries it touched.
    /// </para>
    /// <para>
    /// usage: <c>IlDiff &lt;before.dll&gt; &lt;after.dll&gt; [options]</c>, or <c>IlDiff --rev &lt;revision&gt;
    /// &lt;project.csproj&gt; [options]</c>, which builds the project in Release at the revision in a worktree of its
    /// own and in the working tree, and compares the two. Options: <c>--only &lt;type prefix&gt;</c> restricts both sides
    /// to types whose full name starts with it; <c>--inits</c> lists the after side's field initialisers that read a
    /// field or call something (only those that depend on nothing may change places in a partial split);
    /// <c>--all</c> prints every differing entry whole. Exit 0 SAME, 1 DIFFERENT, 2 a usage or build error.
    /// </para>
    /// </summary>
    internal static class Program
    {
        //How many differing entries are printed whole, per side, unless --all: the rest by their first line
        private const int SHOWN_WHOLE = 4;

        private static int Main(string[] args)
        {
            try
            {
                return Run(args);
            }
            catch (UsageException e)
            {
                Console.Error.WriteLine("[ildiff] " + e.Message);
                Console.Error.WriteLine("usage: IlDiff <before.dll> <after.dll> [--only <type prefix>] [--inits] [--all]");
                Console.Error.WriteLine("       IlDiff --rev <revision> <project.csproj> [--only <type prefix>] [--inits] [--all]");
                return 2;
            }
        }

        private static int Run(string[] args)
        {
            List<string> rest = args.ToList();
            string only = Valued(rest, "--only");
            string revision = Valued(rest, "--rev");
            bool inits = Flag(rest, "--inits");
            bool all = Flag(rest, "--all");

            if (rest.Count != 2 && !(revision != null && rest.Count == 1))
                throw new UsageException(revision != null ? "--rev takes one project" : "two assemblies, or --rev and a project");

            string before, after;
            if (revision != null)
            {
                (before, after) = BuildBoth(revision, rest[0]);
            }
            else
            {
                before = rest[0];
                after = rest[1];
            }

            foreach (string path in new[] { before, after })
                if (!File.Exists(path)) throw new UsageException("no such assembly: " + path);

            List<Entry> initialisers = inits ? new List<Entry>() : null;
            List<Entry> a = IlDump.Read(before);
            List<Entry> b = IlDump.Read(after, initialisers);
            if (only != null)
            {
                a = a.Where(e => e.Owner.StartsWith(only, StringComparison.Ordinal)).ToList();
                b = b.Where(e => e.Owner.StartsWith(only, StringComparison.Ordinal)).ToList();
                initialisers = initialisers?.Where(e => e.Owner.StartsWith(only, StringComparison.Ordinal)).ToList();
            }

            Console.WriteLine($"[ildiff] before {before}: {a.Count} entries");
            Console.WriteLine($"[ildiff] after  {after}: {b.Count} entries" + (only != null ? $" (types {only}*)" : ""));

            if (initialisers != null)
            {
                Console.WriteLine($"[ildiff] {initialisers.Count} field initialiser(s) that read a field or call something:");
                foreach (Entry entry in initialisers)
                    Console.WriteLine(Indent(entry.Text));
            }

            List<Entry> onlyBefore = Missing(a, b);
            List<Entry> onlyAfter = Missing(b, a);
            if (onlyBefore.Count == 0 && onlyAfter.Count == 0)
            {
                Console.WriteLine("[ildiff] SAME: every type, field, method, parameter, attribute and resource is the same");
                return 0;
            }

            Print("ONLY BEFORE", onlyBefore, all);
            Print("ONLY AFTER", onlyAfter, all);
            Console.WriteLine($"[ildiff] DIFFERENT: {onlyBefore.Count} entries only before, {onlyAfter.Count} only after");
            return 1;
        }

        //The entries of `from` that `other` does not hold as many times, as multisets
        private static List<Entry> Missing(List<Entry> from, List<Entry> other)
        {
            Dictionary<string, int> left = other.GroupBy(e => e.Text).ToDictionary(g => g.Key, g => g.Count());
            List<Entry> missing = new();
            foreach (Entry entry in from)
            {
                if (left.TryGetValue(entry.Text, out int count) && count > 0)
                    left[entry.Text] = count - 1;
                else
                    missing.Add(entry);
            }

            return missing;
        }

        private static void Print(string label, List<Entry> entries, bool all)
        {
            for (int i = 0; i < entries.Count; i++)
            {
                bool whole = all || i < SHOWN_WHOLE;
                Console.WriteLine($"{label}: " + (whole ? Indent(entries[i].Text).TrimStart() : entries[i].Head));
            }
        }

        private static string Indent(string text) => string.Join("\n", text.Split('\n').Select(l => "    " + l));

        /// <summary>
        /// Builds <paramref name="project"/> in Release at <paramref name="revision"/>, in a worktree it adds and removes,
        /// and in the working tree. Both are built with the tree's root mapped to one path, so a source path the compiler
        /// writes into the IL (a caller's file path) does not differ by where the tree stands. A revision's build is kept
        /// in the temporary folder by its commit, since a commit's content never changes.
        /// </summary>
        private static (string Before, string After) BuildBoth(string revision, string project)
        {
            string root = Git(Directory.GetCurrentDirectory(), "rev-parse", "--show-toplevel").Trim();
            string commit = Git(root, "rev-parse", "--verify", revision + "^{commit}").Trim();
            string full = Path.GetFullPath(project);
            if (!File.Exists(full)) throw new UsageException("no such project: " + project);

            string relative = Path.GetRelativePath(root, full);
            string assembly = AssemblyName(full);
            string cache = Path.Combine(Path.GetTempPath(), "BS3D-IlDiff");
            string tag = Path.GetFileNameWithoutExtension(full);

            string beforeOut = Path.Combine(cache, commit[..12], tag);
            string before = Path.Combine(beforeOut, assembly + ".dll");
            if (File.Exists(before))
            {
                Console.WriteLine($"[ildiff] {revision} ({commit[..8]}): the build kept from an earlier run");
            }
            else
            {
                string worktree = Path.Combine(cache, "worktree-" + commit[..12]);
                if (Directory.Exists(worktree)) Git(root, "worktree", "remove", "--force", worktree);
                Git(root, "worktree", "add", "--detach", worktree, commit);
                try
                {
                    string inTree = Path.Combine(worktree, relative);
                    if (!File.Exists(inTree)) throw new UsageException($"{relative} does not exist at {revision}");

                    Console.WriteLine($"[ildiff] building {relative} at {revision} ({commit[..8]})");
                    Build(inTree, beforeOut, worktree);
                }
                finally
                {
                    //Only the worktree this run added, which holds nothing but the revision and its build
                    Git(root, "worktree", "remove", "--force", worktree);
                }
            }

            string afterOut = Path.Combine(cache, "working-tree", tag);
            Console.WriteLine($"[ildiff] building {relative} in the working tree");
            Build(full, afterOut, root);
            return (before, Path.Combine(afterOut, assembly + ".dll"));
        }

        private static void Build(string project, string output, string root)
        {
            string log = Run("dotnet", Path.GetDirectoryName(project), out int exit, "build", project, "-c", "Release", "-v", "q",
                "-o", output, "-p:PathMap=" + root + "=/src/");
            if (exit != 0)
                throw new UsageException($"the build of {project} failed:\n{string.Join("\n", log.Split('\n').TakeLast(20))}");
        }

        private static string AssemblyName(string project)
        {
            string declared = XDocument.Load(project).Descendants("AssemblyName").Select(e => e.Value.Trim()).FirstOrDefault();
            return string.IsNullOrEmpty(declared) ? Path.GetFileNameWithoutExtension(project) : declared;
        }

        private static string Git(string directory, params string[] args)
        {
            string output = Run("git", directory, out int exit, args);
            if (exit != 0) throw new UsageException($"git {string.Join(" ", args)} failed: {output.Trim()}");
            return output;
        }

        private static string Run(string file, string directory, out int exit, params string[] args)
        {
            ProcessStartInfo start = new(file)
            {
                WorkingDirectory = directory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            foreach (string arg in args) start.ArgumentList.Add(arg);

            using Process process = Process.Start(start);
            //Both streams are read at once, or a build that fills one pipe waits forever on the other
            var error = process.StandardError.ReadToEndAsync();
            string output = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            exit = process.ExitCode;
            return output + error.Result;
        }

        private static string Valued(List<string> args, string name)
        {
            int at = args.IndexOf(name);
            if (at < 0) return null;
            if (at + 1 >= args.Count) throw new UsageException(name + " takes a value");

            string value = args[at + 1];
            args.RemoveRange(at, 2);
            return value;
        }

        private static bool Flag(List<string> args, string name) => args.Remove(name);

        private sealed class UsageException : Exception
        {
            public UsageException(string message) : base(message)
            {
            }
        }
    }
}
