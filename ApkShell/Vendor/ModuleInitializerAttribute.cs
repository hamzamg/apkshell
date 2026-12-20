using System;

// Polyfill for net48; do not delete: it lets ModuleBootstrap install error-log hooks at load
namespace System.Runtime.CompilerServices
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
    internal sealed class ModuleInitializerAttribute : Attribute { }
}
