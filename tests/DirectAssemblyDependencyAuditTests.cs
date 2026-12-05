namespace Cthangover.ResourceAtlas.Tests
{
    using System.Collections.Generic;
    using Cthangover.Core.Mods;
    using Cthangover.Core.Mods.Testing;

    /// <summary>Checks assembly ownership independently of namespace names and dependency closure.</summary>
    public static class DirectAssemblyDependencyAuditTests
    {
        [ModTest("direct_assembly_dependencies/transitive_reference_warns_until_declared")]
        public static void TransitiveReference()
        {
            var audit = new DirectAssemblyDependencyAudit();
            var consumerAssembly = typeof(DirectAssemblyDependencyAuditTests).Assembly;
            var providerAssembly = typeof(ModInfo).Assembly;
            // The test assembly has a real metadata reference to the assembly containing ModInfo.
            var consumer = new ModInfo { Id = "consumer", Manifest = new ModManifest { Depends = new List<ModDependency> { ModDependency.Parse("middle") } } };
            var middle = new ModInfo { Id = "middle", Manifest = new ModManifest { Depends = new List<ModDependency> { ModDependency.Parse("provider") } } };
            var provider = new ModInfo { Id = "provider" };
            var mods = new IModInfo[] { consumer, middle, provider };

            // No provider registration exists for ordinary framework and kernel references.
            audit.OnAssemblyLoaded(consumerAssembly, consumer.Id);
            ModAssert.Equal(0, audit.Find(mods).Count, "unowned framework and kernel assemblies are outside the mod audit");
            audit.OnAssemblyLoaded(providerAssembly, provider.Id);
            var findings = audit.Find(mods);
            ModAssert.Equal(1, findings.Count, "the middle mod only makes the owning assembly a transitive dependency");
            ModAssert.Equal(AtlasFindingKind.UndeclaredDirectAssemblyUse, findings[0].Kind, "compiled cross-mod references have their own warning");
            ModAssert.Equal(provider.Id, findings[0].OtherMods[0], "the direct dependency is the registered assembly owner");

            consumer.Manifest.Depends.Add(ModDependency.Parse("provider>=0.1.0"));
            ModAssert.Equal(0, audit.Find(mods).Count, "a versioned direct dependency satisfies the warning");
            consumer.Manifest.Depends.RemoveAt(1);
            audit.OnAssemblyUnloading(providerAssembly, provider.Id);
            ModAssert.Equal(0, audit.Find(mods).Count, "unloaded assembly ownership cannot leak into a later scan");
        }
    }
}
