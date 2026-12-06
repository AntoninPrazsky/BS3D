# The IL comparison (Tools/IlDiff, #1320)

Part of [Formats and tools](../formats-and-tools.md).

Whether a refactor changed any compiled C#. It compares two builds of an assembly and answers **SAME** when no type, field, method body, parameter, attribute or embedded resource differs except in what a move of code between files changes. This is the evidence a move rests on: identical IL in a library every executable runs answers a capture and a benchmark for every scene, tier and level at once.

```powershell
# Build the project at a revision (in a worktree of its own, removed afterwards) and in the working tree, then compare
dotnet run --project Tools\IlDiff -c Release -- --rev origin/main BS3DLibs\Prazsky.Core\Prazsky.Core.csproj

# Two assemblies already built
dotnet run --project Tools\IlDiff -c Release -- before.dll after.dll

# Options: --only <type prefix> (both sides), --inits (initialisers that read or call, below), --all (every entry whole)
```

**Exit codes**: 0 SAME, 1 DIFFERENT, 2 a usage or build error. It is an instrument, not a gate, since it needs two builds.

- **`--rev` caching.** It keeps a revision's build in `%TEMP%\BS3D-IlDiff` under its commit, so a second comparison against the same revision builds only the working tree. Both sides are built in Release with the tree's root mapped to one path (`PathMap`), so a source path the compiler writes into the IL does not differ by where the tree stands.
- **What it reads.** Everything goes through `System.Reflection.Metadata`; nothing is loaded or run.
  - Every method body, with tokens resolved to names: a move renumbers the metadata tables.
  - Every signature, parameter name and default, and every local and exception region.
  - Every field's constant and initial data (by content).
  - Properties, events and type layout.
  - Every attribute on a type or member.
  - Embedded resources, by content.
- **What a move changes, and so what it ignores.**
  - **Order.** Everything is compared as a multiset.
  - **Ordinals in compiler-generated names**, which number the declaring method in its type and are blanked to `#`: `DisplayClass12_0`, `<M>b__12_0`, `<>9__12_0`, `g__F|12_0`, `<M>d__12`, a method group's cache `<0>__M`, and `<>f__AnonymousType0`.
  - **The order of field initialisers.** A partial class's files run in an order C# leaves unspecified. The static constructor is therefore compared as a multiset of segments ending at a `stsfld`. An instance constructor's prologue, the initialisers before its base constructor call, is compared as a multiset of segments ending at a `stfld`.
- **⚠ Only initialisers that depend on nothing may change places.** SAME says the same initialisers exist, not that their new order is harmless. `--inits` lists every initialiser segment that reads a field or calls something, so that question is answered by reading the list. A constant getter, `new()` of a type with no static state, and `Array.Empty` are safe; a read of another static of the same class is not.
- **Left out: assembly- and module-level attributes.** They carry the build's identity (the version, the commit SourceLink stamps), so two revisions always differ in them.
- **What it cannot answer**: anything that is not compiled C#, and a change that alters IL on purpose. A shader is answered by its compiled bytes and content by its `.xnb`. A method extracted from the contact handler is answered by the handler's trace ("Frames and the hanging cluster" in [Physics in the game](../game-session/physics-in-the-game.md)).
- **A DIFFERENT is a list to read, not a verdict.** A change made on purpose shows as exactly the entries it touched. A changed parameter default, for example, shows the method and every call in the assembly that relied on the default.
- **Seen to fire**:
  - on a changed `const` figure;
  - on a static initialiser;
  - on an instance property's default;
  - on a parameter default;
  - on one number in an array literal (the data field and the static constructor).

  A build compared with itself answers SAME, and so do the moves of #1313–#1315 and of the builder half of #1316.
