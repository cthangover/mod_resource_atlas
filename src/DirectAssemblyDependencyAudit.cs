namespace Cthangover.ResourceAtlas
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using Cthangover.Core.Mods;
    using Cthangover.Core.Mods.Consumers;

    /// <summary>
    /// Checks the assembly identities emitted for compiled C# references. The registration owner is
    /// authoritative even when different mods and the kernel share a namespace.
    /// </summary>
    public sealed class DirectAssemblyDependencyAudit : IAssemblyConsumer
    {
        private readonly Dictionary<(string Mod, string Assembly), AssemblyName[]> references = new();
        public string Id => "resource_atlas.direct_assembly_dependencies";
        public int Order => 300;

        public void OnAssemblyLoaded(Assembly assembly, string modId)
        {
            references[(modId, assembly.FullName)] = assembly.GetReferencedAssemblies();
        }

        public void OnAssemblyUnloading(Assembly assembly, string modId)
        {
            references.Remove((modId, assembly.FullName));
        }

        /// <summary>Returns diagnostics for the current mod set, after all registrations and before the worker scan.</summary>
        public static List<AtlasFinding> Snapshot(IReadOnlyList<IModInfo> mods)
            => AssemblyConsumerRegistry.Consumers.OfType<DirectAssemblyDependencyAudit>().FirstOrDefault()?.Find(mods)
                ?? new List<AtlasFinding>();

        /// <summary>Finds references to other loaded mods that are absent from the consumer's direct dependency list.</summary>
        public List<AtlasFinding> Find(IReadOnlyList<IModInfo> mods)
        {
            var dependencies = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            foreach (var mod in mods)
                dependencies[mod.Id] = new HashSet<string>(
                    (mod as ModInfo)?.Manifest?.DependencyIds ?? new List<string>(), StringComparer.OrdinalIgnoreCase);

            var owners = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var key in references.Keys)
            {
                if (!dependencies.ContainsKey(key.Mod))
                    continue;
                if (!owners.TryAdd(key.Assembly, key.Mod) && owners[key.Assembly] != key.Mod)
                    owners[key.Assembly] = null;
            }

            var findings = new List<AtlasFinding>();
            var reported = new HashSet<(string Consumer, string Owner)>();
            foreach (var (key, used) in references)
            {
                if (!dependencies.TryGetValue(key.Mod, out var direct))
                    continue;
                foreach (var reference in used)
                {
                    if (!owners.TryGetValue(reference.FullName, out var owner) || owner == null
                        || owner == key.Mod || direct.Contains(owner) || !reported.Add((key.Mod, owner)))
                        continue;
                    findings.Add(new AtlasFinding
                    {
                        Kind = AtlasFindingKind.UndeclaredDirectAssemblyUse,
                        Severity = AtlasSeverity.Warning,
                        ModId = key.Mod,
                        OtherMods = new[] { owner },
                        ResourceKind = "assembly",
                        ResourceId = reference.Name,
                        File = "manifest.json",
                        Message = $"Compiled code references '{reference.Name}'. Add '{owner}' to direct depends.",
                    });
                }
            }
            return findings;
        }
    }
}
