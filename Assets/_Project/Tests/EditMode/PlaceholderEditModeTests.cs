using System;
using System.Reflection;
using Lanefront.AR;
using Lanefront.Core;
using Lanefront.Data;
using Lanefront.Sim;
using NUnit.Framework;

namespace Lanefront.Tests.EditMode
{
    /// <summary>M0 placeholder and architecture boundary validation tests.</summary>
    public sealed class PlaceholderEditModeTests
    {
        [Test]
        public void Placeholder_AlwaysPasses()
        {
            Assert.That(SimAssemblyMarker.AssemblyName, Is.EqualTo("Lanefront.Sim"));
        }

        [Test]
        public void SimAssembly_DoesNotReferenceUnityEngine()
        {
            Assembly simAssembly = typeof(SimAssemblyMarker).Assembly;
            AssemblyName[] referenced = simAssembly.GetReferencedAssemblies();

            for (int i = 0; i < referenced.Length; i++)
            {
                string name = referenced[i].Name;
                Assert.That(name, Does.Not.StartWith("UnityEngine"), "Lanefront.Sim must never reference UnityEngine.");
                Assert.That(name, Does.Not.StartWith("UnityEditor"), "Lanefront.Sim must never reference UnityEditor.");
                Assert.That(name, Does.Not.StartWith("Unity."), "Lanefront.Sim must never reference Unity packages.");
            }
        }

        [Test]
        public void Architecture_AssembliesRespectInwardDependencies()
        {
            AssertDoesNotReferencePrefix(typeof(Log).Assembly, "Lanefront.");
            AssertDoesNotReferencePrefix(typeof(DataAssemblyMarker).Assembly, "Lanefront.Net");
            AssertDoesNotReferencePrefix(typeof(DataAssemblyMarker).Assembly, "Lanefront.AR");
            AssertDoesNotReferencePrefix(typeof(DataAssemblyMarker).Assembly, "Lanefront.Presentation");
            AssertDoesNotReferencePrefix(typeof(DataAssemblyMarker).Assembly, "Lanefront.UI");
            AssertDoesNotReferencePrefix(typeof(DataAssemblyMarker).Assembly, "Lanefront.App");
            AssertDoesNotReferencePrefix(typeof(ISharedOrigin).Assembly, "Lanefront.Sim");
            AssertDoesNotReferencePrefix(typeof(ISharedOrigin).Assembly, "Lanefront.Net");
            AssertDoesNotReferencePrefix(typeof(ISharedOrigin).Assembly, "Lanefront.Presentation");
            AssertDoesNotReferencePrefix(typeof(ISharedOrigin).Assembly, "Lanefront.UI");
            AssertDoesNotReferencePrefix(typeof(ISharedOrigin).Assembly, "Lanefront.App");
        }

        static void AssertDoesNotReferencePrefix(Assembly assembly, string forbiddenPrefix)
        {
            AssemblyName[] referenced = assembly.GetReferencedAssemblies();
            for (int i = 0; i < referenced.Length; i++)
            {
                Assert.That(
                    referenced[i].Name,
                    Does.Not.StartWith(forbiddenPrefix),
                    $"{assembly.GetName().Name} must not depend on {referenced[i].Name}.");
            }
        }
    }
}
