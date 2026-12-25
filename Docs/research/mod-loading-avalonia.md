# Loading mods and their Avalonia views with AssemblyLoadContext

Research for issue [#3](https://github.com/ciN-6/electronic/issues/3), done on 2026-12-25 from primary sources. Claims are cited by URL. Items marked **unverified** were not checked by running code. Avalonia behaviour was read from the `master` branch, not from a pinned release.

## Answer

1. **One copy of the contract and of Avalonia.** A mod's context must return the host's already-loaded assembly for the contract and for Avalonia, and must never serve a copy from the mod's folder. .NET recommends loading shared dependencies into `AssemblyLoadContext.Default`, and returning `null` from `Load` makes the runtime bind the name through the default context. Two copies of one assembly name in one process give two distinct sets of types (`IChip` from the host and from a mod would not match).
2. **No access to another mod's private assembly.** A context only finds what its `Load` returns. Isolation comes from "not finding each other by name". Without extra code, a missing private assembly ends as a bare `FileNotFoundException` that names the assembly but not the mods. For a clear error, the host can read each mod's referenced assembly names before loading anything (`System.Reflection.Metadata`) and report which mod refers to which missing assembly. Throwing from `Load` would also show the error, but the docs discourage it.
3. **Avalonia views from a mod's assembly.** Avalonia finds an `avares://<AssemblyName>/...` URI by searching every assembly already loaded in the process (in any context) for a matching manifest scope name, and only then calls `Assembly.Load`. So the mod assembly must already be loaded in its context when its views are opened, which is true once its types are used. Compiled XAML is found the same way, through a `CompiledAvaloniaXaml.!XamlLoader` type in the assembly that the URI names. Resources and styles work from the mod assembly as long as the URI names that assembly.

**Against V1.** V1's `ModLoadContext` already does the core of 1 and part of 2: contract from the game's context, declared dependencies from their contexts, then the mod folder, then `null`. Four gaps for the electronic design:
- The mod folder is checked before the fallback to the default context. A mod that ships its own `Avalonia*.dll` or contract DLL gets a private second copy. Nothing in V1 prevents it.
- V1 does not check that assembly simple names are unique across mods. Avalonia's `avares` lookup takes the first loaded assembly with a matching name, so a duplicate name can send a URI to the wrong mod.
- The missing-private-assembly case is not reported by mod (see point 2 above).
- V1 contexts are never unloaded, which is the safe choice. Unloading Avalonia-hosted modules is not reliable today (see Evidence, Avalonia).

## Evidence

### AssemblyLoadContext resolution order

- `Load` is the override point. The default implementation returns `null`: [dotnet/runtime, `AssemblyLoadContext.cs`, `Load`](https://github.com/dotnet/runtime/blob/main/src/libraries/System.Private.CoreLib/src/System/Runtime/Loader/AssemblyLoadContext.cs).
- Order for a custom context: `Load`, then fallback to the default context, then the `Resolving` event, then `FileNotFoundException`. Quoted from the design note: fallback to the default context is "attempted to resolve the load in case the assembly was already loaded there", and the `Resolving` event is "the last opportunity" ([dotnet/runtime, `docs/design/features/assemblyloadcontext.md`](https://github.com/dotnet/runtime/blob/main/docs/design/features/assemblyloadcontext.md)).
- The learn page says that returning `null` from `Load` loads the dependencies "into the default context from locations that the runtime uses to load assemblies by default" ([Microsoft Learn, unloadability](https://learn.microsoft.com/en-us/dotnet/standard/assembly/unloadability)). The two statements differ on whether an assembly not yet in the default context is bound there. **Unverified**: which one holds for an Avalonia assembly the host has loaded before any mod. The host always loads Avalonia first, so the practical case is probably covered.
- `ResolveUsingLoad` calls `Load` with no `try`/`catch`, so an exception thrown from `Load` reaches the caller unchanged. Source: [`AssemblyLoadContext.cs`, `ResolveUsingLoad`](https://github.com/dotnet/runtime/blob/main/src/libraries/System.Private.CoreLib/src/System/Runtime/Loader/AssemblyLoadContext.cs). **Unverified** by a test.
- The runtime keeps one assembly per simple name per context. Source: [Microsoft Learn, understanding AssemblyLoadContext](https://learn.microsoft.com/en-us/dotnet/core/dependency-loading/understanding-assemblyloadcontext).
- "There's no binary isolation between these dependencies. They're only isolated by not finding each other by name." Same page.
- Types from the same assembly loaded in two contexts are different types: "They're the same type if and only if they come from the same Assembly instance." Same page, section "Type-conversion issues".
- "Typically don't throw": the docs expect `null` rather than an exception, because throwing ends the search. Same page, "Dynamic dependencies".
- Shared dependencies: "It's recommended that shared dependencies be loaded into AssemblyLoadContext.Default." Same page, "Shared dependencies". Framework assemblies can only be loaded into the default context ([same page](https://learn.microsoft.com/en-us/dotnet/core/dependency-loading/understanding-assemblyloadcontext), and [design note](https://github.com/dotnet/runtime/blob/main/docs/design/features/assemblyloadcontext.md): `System.Private.CoreLib` cannot be loaded into a custom context).

### Missing dependency

- With the default `Load` rules and no `Resolving` handler, a name that no context returns ends in `FileNotFoundException` ([design note](https://github.com/dotnet/runtime/blob/main/docs/design/features/assemblyloadcontext.md)). The message names the simple assembly, not the mods involved.
- To name the mods, the host can read the referenced assembly names of each mod before loading. `MetadataReader.AssemblyReferences` gives them without loading the assembly into a context ([Microsoft Learn, `MetadataReader.AssemblyReferences`](https://learn.microsoft.com/en-us/dotnet/api/system.reflection.metadata.metadatareader.assemblyreferences)). A reference that is neither the contract, Avalonia or the framework, nor a declared dependency, nor the mod's own assembly, is then reported with the mod's id. **Unverified**: that this check is complete for all binding cases (for example, satellite assemblies and type forwarding).

### Avalonia

- `avares` lookup, `StandardAssetLoader.TryGetAssembly`: a URI with the `avares` scheme names its assembly as the host part, resolved through `_assemblyDescriptorResolver.GetAssembly`. Source: [AvaloniaUI/Avalonia, `StandardAssetLoader.cs`](https://github.com/AvaloniaUI/Avalonia/blob/master/src/Avalonia.Base/Platform/StandardAssetLoader.cs). Failures are caught and the lookup returns `false`.
- `AssemblyDescriptorResolver.GetAssembly`: it takes `AppDomain.CurrentDomain.GetAssemblies()`, which includes assemblies from every context, and returns the first one whose manifest scope name matches. Only if none matches does it call `Assembly.Load(name)`. Source: [AvaloniaUI/Avalonia, `src/Avalonia.Base/Platform/Internal/AssemblyDescriptorResolver.cs`](https://github.com/AvaloniaUI/Avalonia/blob/master/src/Avalonia.Base/Platform/Internal/AssemblyDescriptorResolver.cs). Consequence: a mod's `avares` URI resolves only after the mod's assembly is loaded in its context, and two assemblies with the same name make the first one win.
- Compiled XAML: `AvaloniaXamlLoader.Load(Uri)` asks the asset loader for the assembly of the URI, then looks for a type named `CompiledAvaloniaXaml.!XamlLoader` with a `TryLoad` method. If that fails, it falls back to runtime XAML using the asset's assembly as `LocalAssembly`. Source: [AvaloniaUI/Avalonia, `AvaloniaXamlLoader.cs`](https://github.com/AvaloniaUI/Avalonia/blob/master/src/Markup/Avalonia.Markup.Xaml/AvaloniaXamlLoader.cs). The method `AvaloniaXamlLoader.Load(object)` throws unless the XAML was precompiled ("make sure to specify x:Class and include your XAML file as AvaloniaResource"), so a view needs the compiled path.
- Resources: `<AvaloniaResource Include="Assets\**"/>` embeds assets in the assembly that holds the XAML. Assets from another assembly are opened with `avares://MyAssembly/Assets/icon.png`. Styles from another assembly use `StyleInclude Source="avares://MyApp.Shared/..."`. Sources: [AvaloniaUI/Avalonia-Docs, `docs/fundamentals/including-assets.md`](https://github.com/AvaloniaUI/Avalonia-Docs/blob/main/docs/fundamentals/including-assets.md), [`docs/styling/sharing-styles.md`](https://github.com/AvaloniaUI/Avalonia-Docs/blob/main/docs/styling/sharing-styles.md).
- Unloading is not reliable with Avalonia in a context: [issue #13935](https://github.com/AvaloniaUI/Avalonia/issues/13935) (dynamic loading and uninstalling a library with Avalonia controls) and [issue #17129](https://github.com/AvaloniaUI/Avalonia/issues/17129) (an unloaded module keeps observables alive, and a reloaded module's `avares` references still resolve to the old assembly). The second report is the consequence of the first-match lookup quoted above.

### V1 (read only)

- `ModLoadContext.Load` in `RetroComputer.Game/Mods/ModLoadContext.cs` of the `6502-builder` repository: contract from the game's context; a dependency's assembly if the name matches one; a file from the mod folder if it exists; else `null`. It is never collectible.
- `ModLoader.LoadAssembly` in `RetroComputer.Game/Mods/ModLoader.cs`: passes to each mod's context only the assemblies of the mods it declares as dependencies, and loads the mod's assembly with `LoadFromAssemblyPath`. The `ModLoadException` wraps only `BadImageFormatException` and `FileLoadException`, so a missing dependency inside a mod is not wrapped.

## What stays open

- Whether `null` from `Load` binds Avalonia through the default context when the host has loaded it (see the **Unverified** note above). A small spike in a test project would settle it.
- Whether the mod's build can keep the contract and Avalonia out of its output folder. The Microsoft and Avalonia sources read here do not say how; MSBuild options for this were not checked.
- Whether an exception thrown from `Load` is shown to the mod author as the intended `ModLoadException`, and whether any other code path wraps it.
- Whether a mod compiled against one Avalonia version runs with another version of the host, and whether `avares` and compiled XAML depend on the version. Not checked.
- Unloading: whether a hot-reload requirement exists. The Avalonia reports above say it is hard today; the V1 choice (never unload) avoids it.
- Which of these points ADR-0006 should decide: that a mod folder never holds a copy of the contract or Avalonia, and that assembly names are unique across mods.
