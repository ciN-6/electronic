using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;

namespace Electronic.Architecture.Tests;

/// <summary>
/// The compiled types of Core: each in one of the five folders, and in that of its kind. The assembly is read, never
/// loaded nor run: Avalonia is not beside it.
/// </summary>
internal static class CoreCompiledRule
{
    private static readonly (string Interface, string Kind, string Folder)[] Kinds =
    [
        ("Electronic.Contract.IPart", "a part", "Parts"),
        ("Electronic.Contract.Panels.IPanel", "a panel", "Panels"),
        ("Electronic.Contract.IGameMode", "a game mode", "Rules"),
        ("Core.Contract.IValidation", "a validation", "Validations"),
    ];

    private sealed record TypeInMetadata(MetadataReader Reader, TypeDefinition Definition);

    public static string AssemblyPath(string root)
    {
        var configuration = typeof(CoreCompiledRule).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "Configuration").Value!;

        return Path.Combine(root, CoreLayout.Path, "bin", configuration, "net10.0", "Core.dll");
    }

    public static IReadOnlyList<string> Faults(string root)
    {
        var assembly = AssemblyPath(root);
        if (!File.Exists(assembly))
            throw new FileNotFoundException($"{assembly} not found: build the solution first.", assembly);

        // Core and what was copied beside it, the contracts among them, to follow base types and interfaces.
        var types = new Dictionary<string, TypeInMetadata>(StringComparer.Ordinal);
        foreach (var file in Directory.EnumerateFiles(Path.GetDirectoryName(assembly)!, "*.dll"))
        {
            var reader = Read(file);
            foreach (var handle in reader.TypeDefinitions)
                types.TryAdd(FullName(reader, handle), new(reader, reader.GetTypeDefinition(handle)));
        }

        var core = Read(assembly);
        return [.. core.TypeDefinitions.Where(handle => !IsGenerated(core, handle))
            .SelectMany(handle => TypeFaults(core, handle, types))
            .Order(StringComparer.Ordinal)];
    }

    private static IEnumerable<string> TypeFaults(
        MetadataReader reader, TypeDefinitionHandle handle, Dictionary<string, TypeInMetadata> types)
    {
        var name = FullName(reader, handle);
        var outer = handle;
        while (!reader.GetTypeDefinition(outer).GetDeclaringType().IsNil)
            outer = reader.GetTypeDefinition(outer).GetDeclaringType();
        var space = reader.GetString(reader.GetTypeDefinition(outer).Namespace);
        var folder = space.Split('.') is ["Core", var second, ..] ? second : null;

        // A nested type follows its outer type, which is reported once.
        if (outer == handle && name != CoreLayout.ModClass && !CoreLayout.Folders.Contains(folder))
        {
            yield return $"{name} goes into {string.Join(", ", CoreLayout.Folders.Select(f => "Core." + f))}: "
                + $"only {CoreLayout.ModClass} is at the root.";
        }

        var ancestors = Ancestors(new(reader, reader.GetTypeDefinition(handle)), types);
        foreach (var kind in Kinds)
        {
            if (folder != kind.Folder && ancestors.Contains(kind.Interface))
                yield return $"{name} is {kind.Kind}: it goes into Core.{kind.Folder}.";
        }
    }

    /// <summary>The names of the base types and interfaces of a type, direct or not.</summary>
    private static HashSet<string> Ancestors(TypeInMetadata type, Dictionary<string, TypeInMetadata> types)
    {
        var found = new HashSet<string>(StringComparer.Ordinal);
        var left = new Stack<TypeInMetadata>([type]);
        while (left.TryPop(out var current))
        {
            var (reader, definition) = current;
            var parents = definition.GetInterfaceImplementations()
                .Select(handle => reader.GetInterfaceImplementation(handle).Interface)
                .Append(definition.BaseType);

            foreach (var parent in parents)
            {
                if (!parent.IsNil && FullName(reader, parent) is var name && found.Add(name)
                    && types.TryGetValue(name, out var next))
                {
                    left.Push(next);
                }
            }
        }

        return found;
    }

    // Read into memory, so that no file stays locked on Windows.
    private static MetadataReader Read(string assembly) =>
        new PEReader(File.ReadAllBytes(assembly).ToImmutableArray()).GetMetadataReader();

    private static string FullName(MetadataReader reader, EntityHandle handle)
    {
        switch (handle.Kind)
        {
            case HandleKind.TypeDefinition:
                var definition = reader.GetTypeDefinition((TypeDefinitionHandle)handle);
                return Join(reader, definition.GetDeclaringType(), definition.Namespace, definition.Name);
            case HandleKind.TypeReference:
                var reference = reader.GetTypeReference((TypeReferenceHandle)handle);
                var outer = reference.ResolutionScope.Kind == HandleKind.TypeReference ? reference.ResolutionScope : default;
                return Join(reader, outer, reference.Namespace, reference.Name);
            default:
                // A generic type with its arguments, such as Validation<int>: keep the generic type.
                var signature = reader.GetBlobReader(
                    reader.GetTypeSpecification((TypeSpecificationHandle)handle).Signature);
                signature.ReadSignatureTypeCode();
                signature.ReadByte();
                return FullName(reader, signature.ReadTypeHandle());
        }
    }

    private static string Join(MetadataReader reader, EntityHandle outer, StringHandle space, StringHandle name)
    {
        if (!outer.IsNil)
            return $"{FullName(reader, outer)}+{reader.GetString(name)}";

        return space.IsNil ? reader.GetString(name) : $"{reader.GetString(space)}.{reader.GetString(name)}";
    }

    /// <summary>Whether the compiler or Avalonia added the type, or a type it is nested in.</summary>
    private static bool IsGenerated(MetadataReader reader, TypeDefinitionHandle handle)
    {
        var definition = reader.GetTypeDefinition(handle);
        var name = reader.GetString(definition.Name);
        var space = reader.GetString(definition.Namespace);
        var attributes = definition.GetCustomAttributes()
            .Select(attribute => AttributeName(reader, reader.GetCustomAttribute(attribute)))
            .ToList();

        return name.Contains('<') || name.Contains('!')
            || space == "CompiledAvaloniaXaml"
            || attributes.Contains("System.Runtime.CompilerServices.CompilerGeneratedAttribute")
            || (space is "Microsoft.CodeAnalysis" or "System.Runtime.CompilerServices"
                && attributes.Contains("Microsoft.CodeAnalysis.EmbeddedAttribute"))
            || (!definition.GetDeclaringType().IsNil && IsGenerated(reader, definition.GetDeclaringType()));
    }

    private static string AttributeName(MetadataReader reader, CustomAttribute attribute)
    {
        var constructor = attribute.Constructor;
        var type = constructor.Kind == HandleKind.MemberReference
            ? reader.GetMemberReference((MemberReferenceHandle)constructor).Parent
            : reader.GetMethodDefinition((MethodDefinitionHandle)constructor).GetDeclaringType();

        return FullName(reader, type);
    }
}
