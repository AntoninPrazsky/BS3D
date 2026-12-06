using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace BS3D.Tools.IlDiff
{
    /// <summary>One thing the comparison counts: the type it belongs to and its text, which is what is compared.</summary>
    internal readonly record struct Entry(string Owner, string Text)
    {
        /// <summary>The first line, which names what the entry is: enough to find it in the source.</summary>
        public string Head => Text.Split('\n')[0];
    }

    /// <summary>
    /// An assembly as a list of <see cref="Entry"/>s that a move of code between files leaves alone and any change of
    /// behaviour does not (#1320). Read through <see cref="System.Reflection.Metadata"/>: nothing is loaded or run.
    /// <para>
    /// <b>What is in it</b>: every type with its base, interfaces and attributes; every field with its type, constant,
    /// initial data (by content) and attributes, and the instance fields' order where it is the layout (a struct's); every
    /// method with its signature, parameters (names, defaults, marshalling, attributes), attributes, a DllImport's import,
    /// locals, exception regions and IL; every property and event; the assembly's and module's own attributes but the
    /// version stamp; every embedded resource by content. Tokens are resolved to names, because a move renumbers the
    /// metadata tables.
    /// </para>
    /// <para>
    /// <b>What a move changes and this therefore ignores</b>:
    /// <list type="bullet">
    /// <item>The order of everything but a sequential type's instance fields. The lists are compared as multisets.</item>
    /// <item>The ordinal in a compiler-generated name, which is the declaring method's index in its type
    /// (<c>&lt;&gt;c__DisplayClass12_0</c>, <c>&lt;M&gt;b__12_0</c>, <c>&lt;&gt;9__12_0</c>, <c>&lt;M&gt;g__F|12_0</c>,
    /// <c>&lt;M&gt;d__12</c>, a method group's cache <c>&lt;0&gt;__M</c>, <c>&lt;&gt;f__AnonymousType0</c>). It is
    /// blanked to <c>#</c>.</item>
    /// <item>The order of field initialisers. A static constructor is the static initialisers in file order, and a
    /// partial class's files run in an order C# leaves unspecified, so it is compared as a multiset of its segments,
    /// each ending at a <c>stsfld</c>. An explicit <c>static</c> constructor's own statements follow the initialisers in
    /// the same method and IL cannot tell them apart, so its stores are compared as a set too. An instance constructor opens with the instance initialisers, before it calls
    /// the base constructor, and that prologue is compared the same way, each segment ending at a <c>stfld</c>. Only
    /// initialisers that depend on nothing may change places, which is why <see cref="Read"/> lists the segments that
    /// read a field or call something.</item>
    /// <item>The informational version, which carries the commit SourceLink stamps: two revisions always differ in
    /// it.</item>
    /// </list>
    /// </para>
    /// </summary>
    internal static class IlDump
    {
        private static readonly Regex StoreField = new(@" stfld ", RegexOptions.Compiled);
        private static readonly Regex ReadsOrCalls = new(@" (ldfld|ldflda|ldsfld|ldsflda|call|callvirt|newobj) ", RegexOptions.Compiled);
        private static readonly Regex BaseConstructor = new(@" call Void [^ ]+::\.ctor\(", RegexOptions.Compiled);
        private static readonly Regex Offset = new(@"IL_([0-9a-f]{4})", RegexOptions.Compiled);

        /// <summary>
        /// Reads <paramref name="path"/>. The constructor segments that read a field or call something are added to
        /// <paramref name="initialisersThatReadOrCall"/> when it is not null, each with the type it belongs to.
        /// </summary>
        public static List<Entry> Read(string path, List<Entry> initialisersThatReadOrCall = null)
        {
            using FileStream stream = File.OpenRead(path);
            using PEReader pe = new(stream);
            MetadataReader md = pe.GetMetadataReader();
            Names names = new(md);
            List<Entry> result = new();

            foreach (TypeDefinitionHandle th in md.TypeDefinitions)
            {
                TypeDefinition type = md.GetTypeDefinition(th);
                string owner = names.Type(th);

                StringBuilder head = new($"TYPE {owner} : {(type.BaseType.IsNil ? "" : names.Any(type.BaseType))} {type.Attributes}");
                foreach (InterfaceImplementationHandle ih in type.GetInterfaceImplementations())
                    head.Append(" +" + names.Any(md.GetInterfaceImplementation(ih).Interface));
                TypeLayout layout = type.GetLayout();
                if (!layout.IsDefault) head.Append($" layout {layout.PackingSize}/{layout.Size}");
                head.Append(Attributes(md, names, type.GetCustomAttributes()));
                result.Add(new Entry(owner, head.ToString()));

                foreach (FieldDefinitionHandle fh in type.GetFields())
                    result.Add(new Entry(owner, Field(pe, md, names, owner, fh)));

                //Where the order of the instance fields IS the layout (a struct's, laid out in sequence unless it says
                //otherwise, or a class marked so), the order counts: a field moved between a partial struct's files moves
                //in memory, and a vertex declaration's offsets with it (#400)
                if ((type.Attributes & TypeAttributes.LayoutMask) == TypeAttributes.SequentialLayout)
                {
                    List<string> order = type.GetFields().Select(md.GetFieldDefinition)
                        .Where(f => (f.Attributes & FieldAttributes.Static) == 0)
                        .Select(f => Names.Blank(md.GetString(f.Name))).ToList();
                    if (order.Count > 1) result.Add(new Entry(owner, $"FIELD-ORDER {owner}: {string.Join(", ", order)}"));
                }

                foreach (PropertyDefinitionHandle ph in type.GetProperties())
                {
                    PropertyDefinition property = md.GetPropertyDefinition(ph);
                    PropertyAccessors accessors = property.GetAccessors();
                    result.Add(new Entry(owner, $"PROPERTY {owner}::{Names.Blank(md.GetString(property.Name))} "
                        + $"{property.DecodeSignature(names.Provider, null).ReturnType} {property.Attributes}"
                        + $" get {(accessors.Getter.IsNil ? "-" : names.Method(accessors.Getter))}"
                        + $" set {(accessors.Setter.IsNil ? "-" : names.Method(accessors.Setter))}"
                        + Constant(md, property.GetDefaultValue())
                        + Attributes(md, names, property.GetCustomAttributes())));
                }

                foreach (EventDefinitionHandle eh in type.GetEvents())
                {
                    EventDefinition @event = md.GetEventDefinition(eh);
                    EventAccessors accessors = @event.GetAccessors();
                    result.Add(new Entry(owner, $"EVENT {owner}::{Names.Blank(md.GetString(@event.Name))} "
                        + $"{names.Any(@event.Type)} {@event.Attributes}"
                        + $" add {(accessors.Adder.IsNil ? "-" : names.Method(accessors.Adder))}"
                        + $" remove {(accessors.Remover.IsNil ? "-" : names.Method(accessors.Remover))}"
                        + Attributes(md, names, @event.GetCustomAttributes())));
                }

                foreach (MethodDefinitionHandle mh in type.GetMethods())
                    Method(pe, md, names, owner, mh, result, initialisersThatReadOrCall);
            }

            foreach (string attribute in AssemblyAttributes(md, names))
                result.Add(new Entry("", "ASSEMBLY-ATTRIBUTE " + attribute));

            foreach (ManifestResourceHandle rh in md.ManifestResources)
            {
                ManifestResource resource = md.GetManifestResource(rh);
                string content = resource.Implementation.IsNil ? Hash(Resource(pe, resource)) : names.Any(resource.Implementation);
                result.Add(new Entry("", $"RESOURCE {md.GetString(resource.Name)} {resource.Attributes} {content}"));
            }

            return result;
        }

        //The attributes that name the build rather than say what it does: two revisions always differ in them
        private static readonly string[] Identity =
        {
            "System.Reflection.AssemblyInformationalVersionAttribute::",
        };

        //The assembly's and the module's own attributes but the build's identity: an InternalsVisibleTo, a
        //SupportedOSPlatform or a TargetFramework says what the code may do, and was left out with the version (#400)
        private static IEnumerable<string> AssemblyAttributes(MetadataReader md, Names names)
        {
            IEnumerable<CustomAttributeHandle> all = md.GetAssemblyDefinition().GetCustomAttributes()
                .Concat(md.GetModuleDefinition().GetCustomAttributes());
            foreach (CustomAttributeHandle h in all)
            {
                CustomAttribute attribute = md.GetCustomAttribute(h);
                string constructor = names.Any(attribute.Constructor);
                if (Identity.Any(name => constructor.Contains(name, StringComparison.Ordinal))) continue;
                yield return constructor + " " + Convert.ToHexString(md.GetBlobBytes(attribute.Value));
            }
        }

        private static string Field(PEReader pe, MetadataReader md, Names names, string owner, FieldDefinitionHandle fh)
        {
            FieldDefinition field = md.GetFieldDefinition(fh);
            string type = field.DecodeSignature(names.Provider, null);
            StringBuilder text = new($"FIELD {owner}::{Names.Blank(md.GetString(field.Name))} {type} {field.Attributes}");
            text.Append(Constant(md, field.GetDefaultValue()));

            //Initial data (an array or a UTF-8 literal the compiler lays out): its bytes, as many as the field's type holds
            int rva = field.GetRelativeVirtualAddress();
            if (rva != 0)
            {
                PEMemoryBlock block = pe.GetSectionData(rva);
                int size = DataSize(md, field, block.Length);
                text.Append(" data " + Hash(block.GetContent(0, size).ToArray()));
            }

            if (!field.GetMarshallingDescriptor().IsNil) text.Append(" marshal " + Convert.ToHexString(md.GetBlobBytes(field.GetMarshallingDescriptor())));
            int offset = field.GetOffset();
            if (offset >= 0) text.Append(" offset " + offset);
            text.Append(Attributes(md, names, field.GetCustomAttributes()));
            return text.ToString();
        }

        //How many bytes a field's initial data is: its type's declared layout when the compiler made one for it
        //(__StaticArrayInitTypeSize=N), a primitive's own width otherwise, and the rest of the section as a last resort
        private static int DataSize(MetadataReader md, FieldDefinition field, int available)
        {
            BlobReader signature = md.GetBlobReader(field.Signature);
            signature.ReadSignatureHeader();
            SignatureTypeCode code = signature.ReadSignatureTypeCode();
            int size = code switch
            {
                SignatureTypeCode.Boolean or SignatureTypeCode.SByte or SignatureTypeCode.Byte => 1,
                SignatureTypeCode.Char or SignatureTypeCode.Int16 or SignatureTypeCode.UInt16 => 2,
                SignatureTypeCode.Int32 or SignatureTypeCode.UInt32 or SignatureTypeCode.Single => 4,
                SignatureTypeCode.Int64 or SignatureTypeCode.UInt64 or SignatureTypeCode.Double => 8,
                SignatureTypeCode.TypeHandle => LayoutSize(md, signature.ReadTypeHandle()),
                _ => 0,
            };
            return size > 0 && size <= available ? size : available;
        }

        private static int LayoutSize(MetadataReader md, EntityHandle handle) =>
            handle.Kind == HandleKind.TypeDefinition ? md.GetTypeDefinition((TypeDefinitionHandle)handle).GetLayout().Size : 0;

        private static void Method(PEReader pe, MetadataReader md, Names names, string owner, MethodDefinitionHandle mh,
            List<Entry> result, List<Entry> initialisersThatReadOrCall)
        {
            MethodDefinition method = md.GetMethodDefinition(mh);
            string name = names.Method(mh);
            string signature = $"{name} {method.Attributes} {method.ImplAttributes}{Parameters(md, names, method)}"
                + Attributes(md, names, method.GetCustomAttributes());

            //A DllImport's library, entry point and calling flags (CharSet, SetLastError, ExactSpelling) are not an
            //attribute in metadata but the method's import row (#400)
            if ((method.Attributes & MethodAttributes.PinvokeImpl) != 0)
            {
                MethodImport import = method.GetImport();
                string module = import.Module.IsNil ? "" : md.GetString(md.GetModuleReference(import.Module).Name);
                signature += $" import {module}!{md.GetString(import.Name)} {import.Attributes}";
            }

            if (method.RelativeVirtualAddress == 0)
            {
                result.Add(new Entry(owner, $"METHOD {signature} (no body)"));
                return;
            }

            MethodBodyBlock body = pe.GetMethodBody(method.RelativeVirtualAddress);
            string locals = body.LocalSignature.IsNil ? "" :
                string.Join(", ", md.GetStandaloneSignature(body.LocalSignature).DecodeLocalSignature(names.Provider, null));
            string regions = string.Join(";", body.ExceptionRegions.Select(r =>
                $"{r.Kind} {r.TryOffset}+{r.TryLength} {r.HandlerOffset}+{r.HandlerLength} {(r.CatchType.IsNil ? "" : names.Any(r.CatchType))}"));
            string header = $"METHOD {signature} maxstack {body.MaxStack} init {body.LocalVariablesInitialized} locals({locals}) {regions}";
            List<string> il = Il(body, names);
            string methodName = md.GetString(method.Name);

            if (methodName == ".cctor")
            {
                //The static initialisers: one entry per segment ending at a stsfld, so the order the files run in does
                //not count, and what follows the last store (usually ret) as the tail
                int tailStart = Segments(il, il.Count, " stsfld ", owner, $"CCTOR-INIT {owner}", result, initialisersThatReadOrCall);
                result.Add(new Entry(owner, $"{header.Replace("METHOD ", "CCTOR-TAIL ")}\n{Rebase(il.Skip(tailStart).ToList())}"));
                return;
            }

            //An instance constructor that calls its base opens with the instance initialisers; one that chains to this(...)
            //has none (C# emits them only into the constructors that call the base), and a struct's are compared in order
            int baseCall = methodName == ".ctor" && body.ExceptionRegions.Length == 0
                ? il.FindIndex(line => BaseConstructor.IsMatch(line) && !line.Contains(" " + owner + "::.ctor(", StringComparison.Ordinal))
                : -1;
            if (baseCall > 0 && il.Take(baseCall).Any(line => StoreField.IsMatch(line)))
            {
                int restStart = Segments(il, baseCall, " stfld ", owner, $"CTOR-INIT {name}", result, initialisersThatReadOrCall);
                result.Add(new Entry(owner, $"{header}\n{Rebase(il.Skip(restStart).ToList())}"));
                return;
            }

            result.Add(new Entry(owner, $"{header}\n{string.Join("\n", il)}"));
        }

        //Cuts il[0..end) into segments that end at a store of the given kind, adds each as an entry with its offsets
        //counted from its own start, and returns where the unsegmented rest begins
        private static int Segments(List<string> il, int end, string store, string owner, string label, List<Entry> result,
            List<Entry> initialisersThatReadOrCall)
        {
            int start = 0;
            for (int i = 0; i < end; i++)
            {
                if (!il[i].Contains(store, StringComparison.Ordinal))
                    continue;

                string text = Rebase(il.GetRange(start, i - start + 1));
                result.Add(new Entry(owner, $"{label}\n{text}"));
                if (initialisersThatReadOrCall != null && ReadsOrCalls.IsMatch(text))
                    initialisersThatReadOrCall.Add(new Entry(owner, $"{label}\n{text}"));
                start = i + 1;
            }

            return start;
        }

        private static string Parameters(MetadataReader md, Names names, MethodDefinition method)
        {
            StringBuilder text = new();
            foreach (ParameterHandle ph in method.GetParameters())
            {
                Parameter parameter = md.GetParameter(ph);
                text.Append($" param{parameter.SequenceNumber} {md.GetString(parameter.Name)} {parameter.Attributes}");
                text.Append(Constant(md, parameter.GetDefaultValue()));
                if (!parameter.GetMarshallingDescriptor().IsNil)
                    text.Append(" marshal " + Convert.ToHexString(md.GetBlobBytes(parameter.GetMarshallingDescriptor())));
                text.Append(Attributes(md, names, parameter.GetCustomAttributes()));
            }

            foreach (GenericParameterHandle gh in method.GetGenericParameters())
            {
                GenericParameter generic = md.GetGenericParameter(gh);
                text.Append($" generic {md.GetString(generic.Name)} {generic.Attributes}");
                foreach (GenericParameterConstraintHandle ch in generic.GetConstraints())
                    text.Append(" :" + names.Any(md.GetGenericParameterConstraint(ch).Type));
            }

            return text.ToString();
        }

        private static string Constant(MetadataReader md, ConstantHandle handle) =>
            handle.IsNil ? "" : " = " + Convert.ToHexString(md.GetBlobBytes(md.GetConstant(handle).Value));

        private static string Attributes(MetadataReader md, Names names, CustomAttributeHandleCollection attributes)
        {
            List<string> texts = attributes
                .Select(h => md.GetCustomAttribute(h))
                .Select(a => names.Any(a.Constructor) + " " + Convert.ToHexString(md.GetBlobBytes(a.Value)))
                .OrderBy(t => t, StringComparer.Ordinal)
                .ToList();
            return texts.Count == 0 ? "" : " [" + string.Join("; ", texts) + "]";
        }

        private static byte[] Resource(PEReader pe, ManifestResource resource)
        {
            PEMemoryBlock block = pe.GetSectionData(pe.PEHeaders.CorHeader.ResourcesDirectory.RelativeVirtualAddress);
            BlobReader reader = block.GetReader((int)resource.Offset, block.Length - (int)resource.Offset);
            int length = reader.ReadInt32();
            return reader.ReadBytes(length);
        }

        private static string Hash(byte[] bytes) => bytes.Length + ":" + Convert.ToHexString(SHA256.HashData(bytes))[..16];

        private static string Rebase(List<string> lines)
        {
            if (lines.Count == 0)
                return "";

            int origin = Convert.ToInt32(lines[0].Substring(3, 4), 16);
            return string.Join("\n", lines.Select(line => Offset.Replace(line,
                m => "IL+" + (Convert.ToInt32(m.Groups[1].Value, 16) - origin))));
        }

        private static List<string> Il(MethodBodyBlock body, Names names)
        {
            BlobReader reader = body.GetILReader();
            List<string> lines = new();
            while (reader.RemainingBytes > 0)
            {
                int offset = reader.Offset;
                int value = reader.ReadByte();
                if (value == 0xFE)
                    value = 0xFE00 | reader.ReadByte();

                OpCode op = Ops.ByValue[(short)value];
                string operand = op.OperandType switch
                {
                    OperandType.InlineNone => "",
                    OperandType.ShortInlineBrTarget => "IL_" + (reader.ReadSByte() + reader.Offset).ToString("x4"),
                    OperandType.InlineBrTarget => "IL_" + (reader.ReadInt32() + reader.Offset).ToString("x4"),
                    OperandType.ShortInlineI => reader.ReadSByte().ToString(),
                    OperandType.ShortInlineVar => reader.ReadByte().ToString(),
                    OperandType.InlineVar => reader.ReadUInt16().ToString(),
                    OperandType.InlineI => reader.ReadInt32().ToString(),
                    OperandType.InlineI8 => reader.ReadInt64().ToString(),
                    OperandType.ShortInlineR => BitConverter.SingleToInt32Bits(reader.ReadSingle()).ToString("x8"),
                    OperandType.InlineR => BitConverter.DoubleToInt64Bits(reader.ReadDouble()).ToString("x16"),
                    OperandType.InlineString => "\"" + names.String(reader.ReadInt32()) + "\"",
                    OperandType.InlineSwitch => Switch(ref reader),
                    OperandType.InlineSig => "sig " + names.Token(reader.ReadInt32()),
                    _ => names.Token(reader.ReadInt32()),
                };
                lines.Add($"IL_{offset:x4} {op.Name} {operand}".TrimEnd());
            }

            return lines;
        }

        private static string Switch(ref BlobReader reader)
        {
            int count = reader.ReadInt32();
            int[] targets = new int[count];
            for (int i = 0; i < count; i++)
                targets[i] = reader.ReadInt32();

            int origin = reader.Offset;
            return "(" + string.Join(",", targets.Select(t => "IL_" + (origin + t).ToString("x4"))) + ")";
        }

        private static class Ops
        {
            public static readonly Dictionary<short, OpCode> ByValue = typeof(OpCodes)
                .GetFields(BindingFlags.Public | BindingFlags.Static)
                .Select(f => (OpCode)f.GetValue(null))
                .ToDictionary(o => o.Value);
        }
    }

    /// <summary>Names for metadata handles, with the ordinals a move renumbers blanked (see <see cref="IlDump"/>).</summary>
    internal sealed class Names
    {
        private readonly MetadataReader _md;
        public readonly Provider Provider;

        //The ordinal after DisplayClass, b__, <>9__, | and >d__ is the declaring method's index; after < (in <0>__M) the
        //index of a method group's cache in its type; after <>f__AnonymousType the anonymous type's in the assembly
        private static readonly Regex Ordinal = new(@"(DisplayClass|b__|<>9__|\||>d__|<|<>f__AnonymousType)\d+", RegexOptions.Compiled);

        public Names(MetadataReader md)
        {
            _md = md;
            Provider = new Provider(this);
        }

        public static string Blank(string name) => Ordinal.Replace(name, m => m.Groups[1].Value + "#");

        public string Type(TypeDefinitionHandle handle)
        {
            TypeDefinition type = _md.GetTypeDefinition(handle);
            string name = _md.GetString(type.Name);
            if (type.IsNested)
                return Type(type.GetDeclaringType()) + "/" + Blank(name);

            string ns = _md.GetString(type.Namespace);
            return (ns.Length > 0 ? ns + "." : "") + Blank(name);
        }

        public string TypeRef(TypeReferenceHandle handle)
        {
            TypeReference type = _md.GetTypeReference(handle);
            string name = _md.GetString(type.Name);
            if (type.ResolutionScope.Kind == HandleKind.TypeReference)
                return TypeRef((TypeReferenceHandle)type.ResolutionScope) + "/" + name;

            string ns = _md.GetString(type.Namespace);
            return (ns.Length > 0 ? ns + "." : "") + name;
        }

        public string Any(EntityHandle handle) => handle.Kind switch
        {
            HandleKind.TypeDefinition => Type((TypeDefinitionHandle)handle),
            HandleKind.TypeReference => TypeRef((TypeReferenceHandle)handle),
            HandleKind.TypeSpecification => _md.GetTypeSpecification((TypeSpecificationHandle)handle).DecodeSignature(Provider, null),
            HandleKind.MethodDefinition => Method((MethodDefinitionHandle)handle),
            HandleKind.MemberReference => Member((MemberReferenceHandle)handle),
            HandleKind.MethodSpecification => MethodSpec((MethodSpecificationHandle)handle),
            HandleKind.FieldDefinition => Field((FieldDefinitionHandle)handle),
            HandleKind.AssemblyReference => "[" + _md.GetString(_md.GetAssemblyReference((AssemblyReferenceHandle)handle).Name) + "]",
            HandleKind.AssemblyFile => "file " + _md.GetString(_md.GetAssemblyFile((AssemblyFileHandle)handle).Name),
            HandleKind.StandaloneSignature => "standalone",
            _ => handle.Kind.ToString(),
        };

        public string Token(int token) => Any(MetadataTokens.EntityHandle(token));

        public string String(int token) => _md.GetUserString(MetadataTokens.UserStringHandle(token & 0xFFFFFF));

        public string Method(MethodDefinitionHandle handle)
        {
            MethodDefinition method = _md.GetMethodDefinition(handle);
            MethodSignature<string> sig = method.DecodeSignature(Provider, null);
            int generics = method.GetGenericParameters().Count;
            return $"{sig.ReturnType} {Type(method.GetDeclaringType())}::{Blank(_md.GetString(method.Name))}"
                + $"{(generics > 0 ? "`" + generics : "")}({string.Join(",", sig.ParameterTypes)})";
        }

        public string Field(FieldDefinitionHandle handle)
        {
            FieldDefinition field = _md.GetFieldDefinition(handle);
            return $"{field.DecodeSignature(Provider, null)} {Type(field.GetDeclaringType())}::{Blank(_md.GetString(field.Name))}";
        }

        public string Member(MemberReferenceHandle handle)
        {
            MemberReference member = _md.GetMemberReference(handle);
            string parent = Any(member.Parent);
            string name = Blank(_md.GetString(member.Name));
            if (member.GetKind() == MemberReferenceKind.Field)
                return $"{member.DecodeFieldSignature(Provider, null)} {parent}::{name}";

            MethodSignature<string> sig = member.DecodeMethodSignature(Provider, null);
            return $"{sig.ReturnType} {parent}::{name}({string.Join(",", sig.ParameterTypes)})";
        }

        public string MethodSpec(MethodSpecificationHandle handle)
        {
            MethodSpecification spec = _md.GetMethodSpecification(handle);
            return Any(spec.Method) + "<" + string.Join(",", spec.DecodeSignature(Provider, null)) + ">";
        }
    }

    /// <summary>Signatures as text, through <see cref="Names"/>.</summary>
    internal sealed class Provider : ISignatureTypeProvider<string, object>
    {
        private readonly Names _names;

        public Provider(Names names) => _names = names;

        public string GetArrayType(string elementType, ArrayShape shape) => elementType + "[" + new string(',', shape.Rank - 1) + "]";
        public string GetByReferenceType(string elementType) => elementType + "&";
        public string GetFunctionPointerType(MethodSignature<string> signature) => "fnptr(" + string.Join(",", signature.ParameterTypes) + ")";
        public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments) => genericType + "<" + string.Join(",", typeArguments) + ">";
        public string GetGenericMethodParameter(object context, int index) => "!!" + index;
        public string GetGenericTypeParameter(object context, int index) => "!" + index;
        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType + (isRequired ? " modreq(" : " modopt(") + modifier + ")";
        public string GetPinnedType(string elementType) => elementType + " pinned";
        public string GetPointerType(string elementType) => elementType + "*";
        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString();
        public string GetSZArrayType(string elementType) => elementType + "[]";
        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind) => _names.Type(handle);
        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind) => _names.TypeRef(handle);
        public string GetTypeFromSpecification(MetadataReader reader, object context, TypeSpecificationHandle handle, byte rawTypeKind) =>
            reader.GetTypeSpecification(handle).DecodeSignature(this, context);
    }
}
