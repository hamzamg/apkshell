using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.ExceptionServices;
using NUnit.Framework;
using WebPWrapper;

namespace ApkShellext2.Tests
{
    /// <summary>Reflection access to internal guards; InternalsVisibleTo fails (CS1726).</summary>
    internal static class ProductApi
    {
        private const BindingFlags StaticAnyVisibility = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        public static Assembly Assembly
        {
            get { return typeof(WebP).Assembly; }
        }

        private static MethodInfo RequireMethod(Type type, string name)
        {
            MethodInfo method = type.GetMethod(name, StaticAnyVisibility);
            Assert.That(
                method,
                Is.Not.Null,
                "ApkShellext2." + type.Name + "." + name + " was not found. The guard was renamed or moved; " +
                "update TestSupport/ProductApi.cs together with the guard so the regression stays pinned.");
            return method;
        }

        private static Type RequireType(string typeName)
        {
            Type type = Assembly.GetType(typeName, throwOnError: false);
            Assert.That(type, Is.Not.Null, "type " + typeName + " was not found in " + Assembly.FullName);
            return type;
        }

        /// <summary>Calls ValidateDecodeSize, rethrowing the guard's own exception unwrapped.</summary>
        public static void ValidateDecodeSize(int width, int height)
        {
            MethodInfo method = RequireMethod(typeof(WebP), "ValidateDecodeSize");
            try
            {
                method.Invoke(null, new object[] { width, height });
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw; // unreachable: Throw() always rethrows
            }
        }

        /// <summary>Reads a WebP decode limit constant so tests pin the exact limits.</summary>
        public static object DecodeLimitConstant(string name)
        {
            FieldInfo field = typeof(WebP).GetField(name, StaticAnyVisibility);
            Assert.That(field, Is.Not.Null, "ApkShellext2.WebP." + name + " was not found; update TestSupport/ProductApi.cs.");
            return field.GetRawConstantValue();
        }

        /// <summary>Opens via SafeArchive.Open, the shipped entry point with all its gates.</summary>
        public static ArchiveHandle OpenArchive(byte[] bytes)
        {
            return new ArchiveHandle(InvokeSafeArchiveStatic(
                "Open", new MemoryStream(bytes, 0, bytes.Length, false, false)));
        }

        public static ArchiveHandle OpenArchive(Stream stream)
        {
            return new ArchiveHandle(InvokeSafeArchiveStatic("Open", stream));
        }

        /// <summary>Opens with an explicit read budget; production uses the 1 GiB constant.</summary>
        public static ArchiveHandle OpenArchiveWithBudget(byte[] bytes, long maxTotalReadBytes)
        {
            return OpenArchiveWithBudget(
                new MemoryStream(bytes, 0, bytes.Length, false, false), maxTotalReadBytes);
        }

        public static ArchiveHandle OpenArchiveWithBudget(Stream stream, long maxTotalReadBytes)
        {
            ConstructorInfo ctor = SafeArchiveType.GetConstructor(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new[] { typeof(Stream), typeof(long) },
                null);
            Assert.That(ctor, Is.Not.Null,
                "ApkQuickReader.SafeArchive(Stream, long) was not found; update TestSupport/ProductApi.cs.");
            try
            {
                return new ArchiveHandle(ctor.Invoke(new object[] { stream, maxTotalReadBytes }));
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw; // unreachable: Throw() always rethrows
            }
        }

        /// <summary>Disposable reflection handle around one internal SafeArchive.</summary>
        public sealed class ArchiveHandle : IDisposable
        {
            private readonly object handle;

            internal ArchiveHandle(object handle)
            {
                this.handle = handle;
            }

            public int DeclaredEntryCount
            {
                get { return (int)GetInstanceProperty(handle, "DeclaredEntryCount"); }
            }

            public string[] EntryNames
            {
                get
                {
                    List<string> names = new List<string>();
                    foreach (object entry in (IEnumerable)GetInstanceProperty(handle, "Entries"))
                    {
                        names.Add(EntryFullName(entry));
                    }
                    return names.ToArray();
                }
            }

            /// <summary>The legacy fuzzy (case-insensitive, first hit) entry lookup.</summary>
            public object GetEntry(string name)
            {
                return InvokeArchive(handle, "GetEntry", name);
            }

            /// <summary>The ordinal-exact lookup with the legacy fuzzy fallback.</summary>
            public object GetEntryExact(string name)
            {
                return InvokeArchive(handle, "GetEntryExact", name);
            }

            public bool Contains(string name)
            {
                return (bool)InvokeArchive(handle, "Contains", name);
            }

            /// <summary>True for file entries, false for directory entries (and null).</summary>
            public bool IsFile(object entry)
            {
                return (bool)InvokeArchive(handle, "IsFile", entry);
            }

            /// <summary>The declared uncompressed size, or -1 when the archive carries none.</summary>
            public long DeclaredLength(object entry)
            {
                return (long)InvokeArchive(handle, "DeclaredLength", entry);
            }

            /// <summary>Calls SafeArchive.ReadEntryBounded, the sanctioned bounded entry read.</summary>
            public byte[] ReadEntryBounded(object entry, long hardCap, string what)
            {
                return (byte[])InvokeArchive(handle, "ReadEntryBounded", entry, hardCap, what);
            }

            public string EntryFullName(object entry)
            {
                return (string)GetInstanceProperty(entry, "FullName");
            }

            public long EntryLength(object entry)
            {
                return (long)GetInstanceProperty(entry, "Length");
            }

            public long EntryCompressedLength(object entry)
            {
                return (long)GetInstanceProperty(entry, "CompressedLength");
            }

            /// <summary>The raw internal SafeArchive, for product types that take it as an object.</summary>
            public object Internal
            {
                get { return handle; }
            }

            public void Dispose()
            {
                CloseArchive(handle);
            }
        }

        /// <summary>The byte cap an entry is actually read under (hard cap vs ratio allowance).</summary>
        public static long EntryByteLimit(long compressedLength, long hardCap)
        {
            return (long)InvokeSafeArchiveStatic("EntryByteLimit", compressedLength, hardCap);
        }

        /// <summary>Reads a SafeArchive constant so tests pin the shipped limit.</summary>
        public static long SafeArchiveConstant(string name)
        {
            FieldInfo field = SafeArchiveType.GetField(name, StaticAnyVisibility);
            Assert.That(field, Is.Not.Null, "ApkQuickReader.SafeArchive." + name + " was not found; update TestSupport/ProductApi.cs.");
            return Convert.ToInt64(field.GetRawConstantValue());
        }

        // bundletool table of contents (ApkQuickReader.TocPb)

        private static Type TocPbType
        {
            get { return RequireType("ApkQuickReader.TocPb"); }
        }

        /// <summary>Calls internal TocPb.TryReadMinSdk; guard exceptions escape unwrapped.</summary>
        public static bool TryReadTocMinSdk(byte[] data, out int minSdk)
        {
            minSdk = 0;
            MethodInfo method = TocPbType.GetMethod("TryReadMinSdk", StaticAnyVisibility);
            Assert.That(method, Is.Not.Null, "ApkQuickReader.TocPb.TryReadMinSdk was not found; update TestSupport/ProductApi.cs.");
            object[] arguments = { data, 0 };
            try
            {
                bool ok = (bool)method.Invoke(null, arguments);
                minSdk = (int)arguments[1];
                return ok;
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw; // unreachable: Throw() always rethrows
            }
        }

        /// <summary>Reads a TocPb cap (MaxTocPbBytes, MaxDepth, MaxFieldsPerMessage) that ships.</summary>
        public static long TocPbConstant(string name)
        {
            FieldInfo field = TocPbType.GetField(name, StaticAnyVisibility);
            Assert.That(field, Is.Not.Null, "ApkQuickReader.TocPb." + name + " was not found; update TestSupport/ProductApi.cs.");
            return Convert.ToInt64(field.GetRawConstantValue());
        }

        /// <summary>Calls an SVG parser's public Parse(string), matched by exact parameter type.</summary>
        public static object ParseSvg(string typeName, string value)
        {
            Type type = RequireType(typeName);
            MethodInfo method = null;
            foreach (MethodInfo candidate in type.GetMethods(StaticAnyVisibility))
            {
                if (candidate.Name != "Parse")
                {
                    continue;
                }

                ParameterInfo[] parameters = candidate.GetParameters();
                if (parameters.Length == 1 && parameters[0].ParameterType == typeof(string))
                {
                    method = candidate;
                    break;
                }
            }

            Assert.That(
                method,
                Is.Not.Null,
                typeName + ".Parse(string) was not found. The parser was renamed or moved; " +
                "update TestSupport/ProductApi.cs together with the parser so the regression stays pinned.");

            try
            {
                return method.Invoke(null, new object[] { value });
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw; // unreachable: Throw() always rethrows
            }
        }

        /// <summary>Reads a public instance property of a parsed SVG object.</summary>
        public static object ReadSvgProperty(object instance, string name)
        {
            PropertyInfo property = instance.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public);
            Assert.That(
                property,
                Is.Not.Null,
                instance.GetType().Name + "." + name + " was not found; update TestSupport/ProductApi.cs.");
            return property.GetValue(instance, null);
        }

        /// <summary>Calls a public parameterless string method on a parsed SVG object.</summary>
        public static string CallSvgMethod(object instance, string name)
        {
            MethodInfo method = instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public);
            Assert.That(
                method,
                Is.Not.Null,
                instance.GetType().Name + "." + name + " was not found; update TestSupport/ProductApi.cs.");
            return (string)method.Invoke(instance, null);
        }

        /// <summary>Element count; SvgPathSegmentList is only generic IList, so no cast.</summary>
        public static int SvgCount(object list)
        {
            return (int)ReadSvgProperty(list, "Count");
        }

        /// <summary>Indexer access to a parsed SVG collection (see <see cref="SvgCount"/>).</summary>
        public static object SvgItem(object list, int index)
        {
            PropertyInfo item = list.GetType().GetProperty("Item", BindingFlags.Instance | BindingFlags.Public);
            Assert.That(
                item,
                Is.Not.Null,
                list.GetType().Name + ".Item was not found; update TestSupport/ProductApi.cs.");
            return item.GetValue(list, new object[] { index });
        }

        private static Type SafeArchiveType
        {
            get { return RequireType("ApkQuickReader.SafeArchive"); }
        }

        private static object InvokeSafeArchiveStatic(string name, params object[] arguments)
        {
            MethodInfo method = RequireMethod(SafeArchiveType, name);
            try
            {
                return method.Invoke(null, arguments);
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw; // unreachable: Throw() always rethrows
            }
        }

        private static void CloseArchive(object archive)
        {
            if (archive != null)
            {
                ((IDisposable)archive).Dispose();
            }
        }

        /// <summary>Invokes a SafeArchive method, rethrowing the guard's exception unwrapped.</summary>
        private static object InvokeArchive(object archive, string name, params object[] arguments)
        {
            MethodInfo method = archive.GetType().GetMethod(
                name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(
                method,
                Is.Not.Null,
                archive.GetType().Name + "." + name + " was not found; update TestSupport/ProductApi.cs.");
            try
            {
                return method.Invoke(archive, arguments);
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw; // unreachable: Throw() always rethrows
            }
        }

        // Shared binary format parsers: internal AxmlParser and ArscParser over real fixtures.

        private static Type AxmlParserType
        {
            get { return RequireType("ApkQuickReader.AxmlParser"); }
        }

        private static Type ArscParserType
        {
            get { return RequireType("ApkQuickReader.ArscParser"); }
        }

        private static Type ApkResourceType
        {
            get { return RequireType("ApkQuickReader.ApkResource"); }
        }

        /// <summary>Creates the parser like ApkReader.createImage, with shipping icon defaults.</summary>
        public static object NewAxmlParser(byte[] table, bool resolveReferences)
        {
            ConstructorInfo ctor = AxmlParserType.GetConstructor(
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new[] { typeof(byte[]), typeof(bool), typeof(bool), typeof(bool), typeof(Action<string>) },
                null);
            Assert.That(
                ctor,
                Is.Not.Null,
                "ApkQuickReader.AxmlParser(byte[], bool, bool, bool, Action<string>) was not found; " +
                "update TestSupport/ProductApi.cs together with the parser so the regression stays pinned.");
            try
            {
                return ctor.Invoke(new object[] { table, resolveReferences, false, false, (Action<string>)(_ => { }) });
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw; // unreachable: Throw() always rethrows
            }
        }

        /// <summary>The ArscParser an AxmlParser resolves references through.</summary>
        public static object ArscOf(object axmlParser)
        {
            FieldInfo field = AxmlParserType.GetField("arsc", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "ApkQuickReader.AxmlParser.arsc was not found; update TestSupport/ProductApi.cs.");
            return field.GetValue(axmlParser);
        }

        /// <summary>QuickSearchCompressedXml: the rendered attribute value.</summary>
        public static string AxmlAttribute(object parser, byte[] xml, string xpath, string attribute)
        {
            return (string)InvokeInstance(parser, "QuickSearchCompressedXml", xml, xpath, attribute, false);
        }

        public static string AxmlStringPool(object parser, byte[] bytes, uint id)
        {
            return (string)InvokeInstance(parser, "QuickSearchStringPool", bytes, id);
        }

        public static string AxmlResourceMap(object parser, byte[] bytes, uint id)
        {
            return (string)InvokeInstance(parser, "QuickSearchCompressedXMlResMap", bytes, id);
        }

        public static string AxmlStringPoolOrResourceMap(object parser, byte[] bytes, uint id)
        {
            return (string)InvokeInstance(parser, "QuickSearchCompressedXmlStringPoolAndResMap", bytes, id);
        }

        public static System.Xml.XmlDocument AxmlExtract(object parser, byte[] xml)
        {
            return (System.Xml.XmlDocument)InvokeInstance(parser, "ExtractCompressedXml", xml);
        }

        /// <summary>ResolveIconValue: id first, then name; "android:" refused, "res/" is a path.</summary>
        public static string AxmlResolveIconValue(object parser, string value, uint referenceId)
        {
            return (string)InvokeInstance(parser, "ResolveIconValue", value, referenceId);
        }

        /// <summary>SigningBlockReader.Read(Stream): the packer named by the apk signing block.</summary>
        public static string SigningBlockPacker(Stream stream)
        {
            Type type = RequireType("ApkQuickReader.SigningBlockReader");
            MethodInfo read = type.GetMethod(
                "Read",
                StaticAnyVisibility,
                null,
                new[] { typeof(Stream) },
                null);
            Assert.That(
                read,
                Is.Not.Null,
                "ApkQuickReader.SigningBlockReader.Read(Stream) was not found; " +
                "update TestSupport/ProductApi.cs together with the reader so the regression stays pinned.");
            try
            {
                return (string)read.Invoke(null, new object[] { stream });
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                throw ex.InnerException;
            }
        }

        /// <summary>FindResourceId: name lookup across packages, smallest id wins.</summary>
        public static uint ArscFindResourceId(object arsc, string typeName, string entryName)
        {
            return (uint)InvokeInstance(arsc, "FindResourceId", typeName, entryName);
        }

        /// <summary>QuickSearchResource(id): the resolved configs/values, following references.</summary>
        public static object ArscQuickSearchResource(object arsc, uint id)
        {
            return InvokeInstance(arsc, "QuickSearchResource", id);
        }

        public static uint ResourceCount(object resource)
        {
            return (uint)GetInstanceProperty(resource, "Count");
        }

        public static string ResourceValue(object resource, int index)
        {
            // ApkResource exposes "values" as a public field; List indexer is named "Item".
            FieldInfo valuesField = resource.GetType().GetField("values", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(valuesField, Is.Not.Null, resource.GetType().Name + ".values was not found; update TestSupport/ProductApi.cs.");
            object values = valuesField.GetValue(resource);
            PropertyInfo item = values.GetType().GetProperty("Item", BindingFlags.Instance | BindingFlags.Public);
            Assert.That(item, Is.Not.Null, values.GetType().Name + ".Item was not found; update TestSupport/ProductApi.cs.");
            return (string)item.GetValue(values, new object[] { index });
        }

        /// <summary>Reads one of the parser caps (MaxResourceConfigSize, ...).</summary>
        public static long ArscConstant(string name)
        {
            FieldInfo field = ArscParserType.GetField(name, StaticAnyVisibility);
            Assert.That(field, Is.Not.Null, "ApkQuickReader.ArscParser." + name + " was not found; update TestSupport/ProductApi.cs.");
            return Convert.ToInt64(field.GetRawConstantValue());
        }

        private static PropertyInfo RequireInstanceProperty(object instance, string name)
        {
            PropertyInfo property = instance.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(
                property,
                Is.Not.Null,
                instance.GetType().Name + "." + name + " was not found; update TestSupport/ProductApi.cs.");
            return property;
        }

        private static object GetInstanceProperty(object instance, string name)
        {
            return RequireInstanceProperty(instance, name).GetValue(instance, null);
        }

        private static object InvokeInstance(object instance, string name, params object[] arguments)
        {
            MethodInfo method = instance.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Assert.That(
                method,
                Is.Not.Null,
                instance.GetType().Name + "." + name + " was not found. The parser was renamed or moved; " +
                "update TestSupport/ProductApi.cs together with the parser so the regression stays pinned.");
            try
            {
                return method.Invoke(instance, arguments);
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw; // unreachable: Throw() always rethrows
            }
        }
        // --- Rename-pattern variable catalog (ApkShellext2\Preferences\RenameVariableCatalog.cs) ---

        private static Type RenameVariableCatalogType
        {
            get { return RequireType("ApkShellext2.RenameVariableCatalog"); }
        }

        private static IReadOnlyList<object> RenameVariables(object list)
        {
            List<object> items = new List<object>();
            foreach (object item in (IEnumerable)list)
            {
                items.Add(item);
            }
            return items;
        }

        private static IReadOnlyList<string> RenameVariableProperty(string propertyName)
        {
            PropertyInfo variables = RenameVariableCatalogType.GetProperty("Variables", StaticAnyVisibility);
            Assert.That(
                variables,
                Is.Not.Null,
                "RenameVariableCatalog.Variables was not found. The catalog was renamed or moved; " +
                "update TestSupport/ProductApi.cs together with it.");
            List<string> values = new List<string>();
            foreach (object variable in RenameVariables(variables.GetValue(null, null)))
            {
                values.Add((string)RequireInstanceProperty(variable, propertyName).GetValue(variable, null));
            }
            return values;
        }

        /// <summary>The ordered "%token%" strings the Settings window offers.</summary>
        public static IReadOnlyList<string> RenameVariableTokens()
        {
            return RenameVariableProperty("Token");
        }

        /// <summary>The ordered one-line descriptions shown next to the tokens.</summary>
        public static IReadOnlyList<string> RenameVariableDescriptions()
        {
            return RenameVariableProperty("Description");
        }

        /// <summary>The text %FileSize% expands to for the file at <paramref name="path"/>.</summary>
        public static string FileSize(string path)
        {
            Type utility = RequireType("ApkShellext2.Utility");
            MethodInfo method = RequireMethod(utility, "getFileSize");
            return (string)method.Invoke(null, new object[] { path });
        }

        /// <summary>A string of Properties.NonLocalizeResources, by property name.</summary>
        public static string NonLocalizeString(string name)
        {
            Type resources = RequireType("ApkShellext2.Properties.NonLocalizeResources");
            PropertyInfo property = resources.GetProperty(name, StaticAnyVisibility);
            Assert.That(
                property,
                Is.Not.Null,
                "NonLocalizeResources." + name + " was not found. The resource was renamed or moved; " +
                "update TestSupport/ProductApi.cs together with it.");
            return (string)property.GetValue(null, null);
        }

        /// <summary>The tip text the info tip handler renders for <paramref name="path"/>.</summary>
        public static string RenderInfoTip(string path)
        {
            Type renderer = RequireType("ApkShellext2.InfoTipRenderer");
            MethodInfo render = RequireMethod(renderer, "Render");
            try
            {
                return (string)render.Invoke(null, new object[] { path, "test" });
            }
            catch (TargetInvocationException ex)
            {
                throw ex.InnerException;
            }
        }

        /// <summary>The ordered tokens a given page accepts ("Rename", "InfoTip", "Both").</summary>
        public static IReadOnlyList<string> RenameVariableTokensFor(string pageName)
        {
            Type pages = RequireType("ApkShellext2.PatternVariablePages");
            MethodInfo forPage = RenameVariableCatalogType.GetMethod("For", StaticAnyVisibility);
            Assert.That(
                forPage,
                Is.Not.Null,
                "RenameVariableCatalog.For was not found. The catalog was renamed or moved; " +
                "update TestSupport/ProductApi.cs together with it.");
            object page = Enum.Parse(pages, pageName);
            List<string> tokens = new List<string>();
            foreach (object variable in RenameVariables(forPage.Invoke(null, new[] { page })))
            {
                tokens.Add((string)RequireInstanceProperty(variable, "Token").GetValue(variable, null));
            }
            return tokens;
        }

        /// <summary>The copyable list a page shows: one "%token% - description" line each.</summary>
        public static string RenameVariableDescribe(string pageName)
        {
            Type pages = RequireType("ApkShellext2.PatternVariablePages");
            MethodInfo describe = RenameVariableCatalogType.GetMethod("Describe", StaticAnyVisibility);
            Assert.That(
                describe,
                Is.Not.Null,
                "RenameVariableCatalog.Describe was not found. The catalog was renamed or moved; " +
                "update TestSupport/ProductApi.cs together with it.");
            return (string)describe.Invoke(null, new[] { Enum.Parse(pages, pageName) });
        }

        /// <summary>Pure catalog insertion returning text and caret, no control needed.</summary>
        public static object RenameVariableInsert(string text, int selectionStart, int selectionLength, string token)
        {
            MethodInfo insert = RenameVariableCatalogType.GetMethod("Insert", StaticAnyVisibility);
            Assert.That(
                insert,
                Is.Not.Null,
                "RenameVariableCatalog.Insert was not found. The catalog was renamed or moved; " +
                "update TestSupport/ProductApi.cs together with it.");
            try
            {
                return insert.Invoke(null, new object[] { text, selectionStart, selectionLength, token });
            }
            catch (TargetInvocationException ex) when (ex.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                throw; // unreachable: Throw() always rethrows
            }
        }

        public static string PatternInsertionText(object insertion)
        {
            return (string)GetInstanceProperty(insertion, "Text");
        }

        public static int PatternInsertionCaret(object insertion)
        {
            return (int)GetInstanceProperty(insertion, "CaretPosition");
        }

        // --- %variable% constants ReplaceVariables compares against (NonLocalizeResources.resx) ---

        /// <summary>NonLocalizeResources var* constants, the tokens ReplaceVariables compares.</summary>
        public static IReadOnlyDictionary<string, string> NonLocalizeVariableConstants()
        {
            Type type = RequireType("ApkShellext2.Properties.NonLocalizeResources");
            Dictionary<string, string> values = new Dictionary<string, string>();
            foreach (PropertyInfo property in type.GetProperties(StaticAnyVisibility))
            {
                if (property.PropertyType == typeof(string) && property.Name.StartsWith("var", StringComparison.Ordinal))
                {
                    values[property.Name] = (string)property.GetValue(null, null);
                }
            }
            return values;
        }
    }
}
