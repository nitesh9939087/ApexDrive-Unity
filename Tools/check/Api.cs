using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

/// <summary>
/// Looks into compiled scripts for what .NET Standard 2.1, and so Unity, does not know. check.sh has to compile against .NET 10, where such things exist.
/// Types are certain: netstandard.dll of .NET lists the types of .NET Standard 2.1. Members are compared with the list below, written by hand: it covers the common types, not all.
/// </summary>
static class Api
{
    // TYPE: what is newer than .NET Standard 2.1. Name: every overload; Name(A,B: the overloads that begin so; Name`1: only the generic one.
    const string Newer = @"
System.Math: ILogB Log2 ScaleB BitDecrement BitIncrement CopySign FusedMultiplyAdd MaxMagnitude MinMagnitude SinCos ReciprocalEstimate ReciprocalSqrtEstimate Tau BigMul(Int64 BigMul(UInt DivRem(Byte,Byte) DivRem(Int16,Int16) DivRem(Int32,Int32) DivRem(Int64,Int64) DivRem(SByte DivRem(UInt Clamp(IntPtr Clamp(UIntPtr
System.MathF: ILogB Log2 ScaleB BitDecrement BitIncrement CopySign FusedMultiplyAdd MaxMagnitude MinMagnitude SinCos ReciprocalEstimate ReciprocalSqrtEstimate Tau
System.String: CopyTo(Span TryCopyTo ReplaceLineEndings EnumerateRunes
System.Char: IsAscii IsAsciiDigit IsAsciiLetter IsAsciiLetterLower IsAsciiLetterUpper IsAsciiLetterOrDigit IsAsciiHexDigit IsAsciiHexDigitLower IsAsciiHexDigitUpper IsBetween Equals(Char,StringComparison
System.Array: Clear(Array) MaxLength
System.Convert: ToHexString ToHexStringLower FromHexString TryToHexString TryToHexStringLower
System.BitConverter: UInt32BitsToSingle SingleToUInt32Bits DoubleToUInt64Bits UInt64BitsToDouble
System.DateTime: Microsecond Nanosecond AddMicroseconds TryParse(String,IFormatProvider,DateTime& TryParse(ReadOnlySpan<Char>,IFormatProvider,DateTime& Parse(ReadOnlySpan<Char>,IFormatProvider)
System.DateTimeOffset: Microsecond Nanosecond AddMicroseconds TotalOffsetMinutes TryParse(String,IFormatProvider,DateTimeOffset&
System.TimeSpan: Nanoseconds Microseconds TotalNanoseconds TotalMicroseconds FromMicroseconds NanosecondsPerTick TicksPerMicrosecond
System.Random: Shared NextInt64 NextSingle GetItems Shuffle GetString GetHexString
System.Guid: CreateVersion7 AllBitsSet Variant Version TryParse(String,IFormatProvider
System.Enum: GetValues`1 GetNames`1 GetName`1 IsDefined`1 GetValuesAsUnderlyingType GetValuesAsUnderlyingType`1 TryFormat Parse(Type,ReadOnlySpan Parse`1(ReadOnlySpan TryParse`1(ReadOnlySpan TryParse(Type,ReadOnlySpan
System.Environment: TickCount64 ProcessId ProcessPath IsPrivilegedProcess CpuUsage
System.GC: AllocateArray AllocateUninitializedArray GetTotalAllocatedBytes GetTotalPauseDuration RefreshMemoryLimit
System.MemoryExtensions: Sort`1 Sort`2 Count ContainsAny ContainsAnyExcept ContainsAnyInRange IndexOfAnyExcept LastIndexOfAnyExcept IndexOfAnyInRange Replace ReplaceAny CommonPrefixLength EnumerateLines EnumerateRunes Split SplitAny
System.HashCode: AddBytes
System.Type: IsAssignableTo GetEnumValuesAsUnderlyingType IsFunctionPointer
System.ArgumentNullException: ThrowIfNull
System.ArgumentException: ThrowIfNullOrEmpty ThrowIfNullOrWhiteSpace
System.ArgumentOutOfRangeException: ThrowIfZero ThrowIfNegative ThrowIfNegativeOrZero ThrowIfGreaterThan ThrowIfGreaterThanOrEqual ThrowIfLessThan ThrowIfLessThanOrEqual ThrowIfEqual ThrowIfNotEqual
System.ObjectDisposedException: ThrowIf
System.Delegate: EnumerateInvocationList HasSingleTarget
System.Collections.Generic.List`1: EnsureCapacity Slice
System.Collections.Generic.Dictionary`2: Capacity GetAlternateLookup TryGetAlternateLookup
System.Collections.Generic.HashSet`1: Capacity TrimExcess(Int32 GetAlternateLookup TryGetAlternateLookup
System.Collections.Generic.Queue`1: EnsureCapacity Capacity TrimExcess(Int32
System.Collections.Generic.Stack`1: EnsureCapacity Capacity TrimExcess(Int32
System.Collections.Generic.SortedList`2: GetKeyAtIndex GetValueAtIndex SetValueAtIndex
System.Collections.Generic.EqualityComparer`1: Create
System.Collections.Generic.CollectionExtensions: AddRange InsertRange CopyTo AsReadOnly
System.Collections.Concurrent.ConcurrentDictionary`2: TryRemove(KeyValuePair Comparer GetAlternateLookup
System.Collections.BitArray: HasAllSet HasAnySet
System.Linq.Enumerable: Chunk MaxBy MinBy DistinctBy ExceptBy IntersectBy UnionBy TryGetNonEnumeratedCount Order OrderDescending Index CountBy AggregateBy LeftJoin RightJoin Shuffle Sequence InfiniteSequence Zip`2 Zip`3(IEnumerable<!!0>,IEnumerable<!!1>,IEnumerable ElementAt`1(IEnumerable<!!0>,Index ElementAtOrDefault`1(IEnumerable<!!0>,Index Take`1(IEnumerable<!!0>,Range FirstOrDefault`1(IEnumerable<!!0>,!!0 LastOrDefault`1(IEnumerable<!!0>,!!0 SingleOrDefault`1(IEnumerable<!!0>,!!0 FirstOrDefault`1(IEnumerable<!!0>,Func<!!0,Boolean>,!!0 LastOrDefault`1(IEnumerable<!!0>,Func<!!0,Boolean>,!!0 SingleOrDefault`1(IEnumerable<!!0>,Func<!!0,Boolean>,!!0 Max`1(IEnumerable<!!0>,IComparer Min`1(IEnumerable<!!0>,IComparer ToDictionary`2(IEnumerable<KeyValuePair ToDictionary`2(IEnumerable<ValueTuple
System.Text.StringBuilder: GetChunks Replace(ReadOnlySpan
System.Text.Encoding: Latin1 TryGetBytes TryGetChars CreateTranscodingStream
System.IO.File: Move(String,String,Boolean ReadLinesAsync AppendAllBytes AppendAllBytesAsync OpenHandle CreateSymbolicLink ResolveLinkTarget WriteAllBytes(String,ReadOnlySpan WriteAllText(String,ReadOnlySpan AppendAllText(String,ReadOnlySpan
System.IO.Directory: CreateTempSubdirectory CreateSymbolicLink ResolveLinkTarget
System.IO.FileInfo: MoveTo(String,Boolean
System.IO.FileSystemInfo: LinkTarget CreateAsSymbolicLink ResolveLinkTarget UnixFileMode
System.IO.Path: Exists EndsInDirectorySeparator TrimEndingDirectorySeparator Join(String[] Combine(ReadOnlySpan
System.IO.Stream: ReadExactly ReadExactlyAsync ReadAtLeast ReadAtLeastAsync
System.IO.TextReader: ReadLineAsync(CancellationToken ReadToEndAsync(CancellationToken
System.IO.StreamReader: ReadLineAsync(CancellationToken ReadToEndAsync(CancellationToken
System.IO.BinaryReader: Read7BitEncodedInt Read7BitEncodedInt64 ReadExactly
System.IO.BinaryWriter: Write7BitEncodedInt Write7BitEncodedInt64
System.Threading.Thread: UnsafeStart
System.Threading.ThreadPool: PendingWorkItemCount CompletedWorkItemCount ThreadCount
System.Threading.Interlocked: And Or Increment(UInt Decrement(UInt Add(UInt Read(UInt Exchange(UInt Exchange(Byte CompareExchange(UInt CompareExchange(Byte
System.Threading.CancellationToken: UnsafeRegister Register(Action<Object,CancellationToken
System.Threading.CancellationTokenSource: CancelAsync TryReset
System.Threading.Tasks.Task: WaitAsync WhenEach
System.Threading.Tasks.Task`1: WaitAsync
System.Threading.Tasks.Parallel: ForEachAsync ForAsync
System.Threading.Tasks.ValueTask: CompletedTask FromResult FromException FromCanceled
System.Threading.Tasks.TaskCompletionSource`1: SetCanceled(CancellationToken SetFromTask TrySetFromTask
System.Net.IPEndPoint: Parse TryParse
System.Net.Dns: GetHostAddressesAsync(String,CancellationToken GetHostAddressesAsync(String,AddressFamily GetHostEntryAsync(String,CancellationToken GetHostEntry(String,AddressFamily
System.Net.Sockets.UdpClient: ReceiveAsync(CancellationToken SendAsync(ReadOnlyMemory Send(ReadOnlySpan
System.Net.Sockets.TcpClient: ConnectAsync(String,Int32,CancellationToken ConnectAsync(IPAddress,Int32,CancellationToken ConnectAsync(IPEndPoint
System.Net.Http.HttpClient: Send GetStringAsync(String,CancellationToken GetByteArrayAsync(String,CancellationToken GetStreamAsync(String,CancellationToken
System.Net.Http.HttpContent: ReadAsStringAsync(CancellationToken ReadAsByteArrayAsync(CancellationToken ReadAsStreamAsync(CancellationToken ReadAsStream
System.Security.Cryptography.SHA1: HashData HashDataAsync TryHashData HashSizeInBytes
System.Security.Cryptography.SHA256: HashData HashDataAsync TryHashData HashSizeInBytes
System.Security.Cryptography.SHA512: HashData HashDataAsync TryHashData HashSizeInBytes
System.Security.Cryptography.MD5: HashData HashDataAsync TryHashData HashSizeInBytes
System.Security.Cryptography.HMACSHA256: HashData HashDataAsync TryHashData HashSizeInBytes
System.Security.Cryptography.RandomNumberGenerator: GetBytes(Int32) GetItems GetString GetHexString Shuffle
System.Security.Cryptography.HashAlgorithm: ComputeHashAsync
System.Security.Cryptography.SymmetricAlgorithm: EncryptCbc DecryptCbc EncryptEcb DecryptEcb EncryptCfb DecryptCfb SetKey
System.Diagnostics.Stopwatch: GetElapsedTime
System.Diagnostics.Process: WaitForExitAsync Kill(Boolean
System.Runtime.InteropServices.MemoryMarshal: GetArrayDataReference CreateReadOnlySpanFromNullTerminated
System.Text.RegularExpressions.Regex: Count EnumerateMatches EnumerateSplits IsMatch(ReadOnlySpan
";
    // TYPES that have grown so much that it is shorter to say what was there before.
    const string Numbers = "CompareTo Equals GetHashCode GetTypeCode Parse(String Parse(ReadOnlySpan<Char>,NumberStyles ToString TryFormat(Span<Char> TryParse(String,{0} TryParse(String,NumberStyles TryParse(ReadOnlySpan<Char>,{0} TryParse(ReadOnlySpan<Char>,NumberStyles MaxValue MinValue", Reals = Numbers + " Epsilon NaN NegativeInfinity PositiveInfinity IsFinite IsInfinity IsNaN IsNegative IsNegativeInfinity IsNormal IsPositiveInfinity IsSubnormal op_Equality op_Inequality op_LessThan op_LessThanOrEqual op_GreaterThan op_GreaterThanOrEqual",
        Flat = ".ctor(Single CopyTo(Single[] Equals GetHashCode Length LengthSquared ToString Abs Add Clamp Distance DistanceSquared Divide Dot Lerp({0},{0},Single Max Min Multiply Negate Normalize Reflect SquareRoot Subtract Transform TransformNormal One Zero UnitX UnitY UnitZ UnitW X Y Z W op_Addition op_Subtraction op_Multiply op_Division op_Equality op_Inequality op_UnaryNegation";
    static readonly Dictionary<string, string[]> newer = Newer.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim().Split(": ")).Where(p => p.Length == 2).ToDictionary(p => p[0], p => p[1].Split(' ')), only = Only();
    static Dictionary<string, string[]> Only()
    {
        var d = new Dictionary<string, string[]>(); foreach (var n in new[] { "Byte", "SByte", "Int16", "UInt16", "Int32", "UInt32", "Int64", "UInt64" }) d["System." + n] = string.Format(Numbers, n + "&").Split(' '); foreach (var n in new[] { "Single", "Double" }) d["System." + n] = string.Format(Reals, n + "&").Split(' '); foreach (var n in new[] { "Vector2", "Vector3", "Vector4" }) d["System.Numerics." + n] = (string.Format(Flat, n) + " .ctor(Vector2 .ctor(Vector3" + (n == "Vector3" ? " Cross" : "")).Split(' ');
        d["System.Numerics.Quaternion"] = ".ctor X Y Z W Identity IsIdentity Add Concatenate Conjugate CreateFromAxisAngle CreateFromRotationMatrix CreateFromYawPitchRoll Divide Dot Equals GetHashCode Inverse Length LengthSquared Lerp Multiply Negate Normalize Slerp Subtract ToString op_Addition op_Subtraction op_Multiply op_Division op_Equality op_Inequality op_UnaryNegation".Split(' ');
        d["System.Numerics.Matrix4x4"] = (".ctor Identity IsIdentity Translation Add CreateBillboard CreateConstrainedBillboard CreateFromAxisAngle CreateFromQuaternion CreateFromYawPitchRoll CreateLookAt( CreateOrthographic CreateOrthographicOffCenter CreatePerspective CreatePerspectiveFieldOfView CreatePerspectiveOffCenter CreateReflection CreateRotationX CreateRotationY CreateRotationZ CreateScale CreateShadow CreateTranslation CreateWorld Decompose Equals GetDeterminant GetHashCode Invert Lerp Multiply Negate Subtract ToString Transform Transpose op_Addition op_Subtraction op_Multiply op_Equality op_Inequality op_UnaryNegation" + string.Concat(Enumerable.Range(1, 4).SelectMany(i => Enumerable.Range(1, 4).Select(j => " M" + i + j)))).Split(' ');
        return d;
    }
    // The compiler itself puts these in where .NET has them, and something else where it has not.
    static readonly HashSet<string> own = new[] { "SwitchExpressionException", "DefaultInterpolatedStringHandler", "RefSafetyRulesAttribute", "NullableAttribute", "NullableContextAttribute", "NullablePublicOnlyAttribute", "ScopedRefAttribute" }.Select(n => "System.Runtime.CompilerServices." + n).ToHashSet();
    static bool Fits(string[] list, string name, int generic, string with)
    {
        string full = generic > 0 ? name + "`" + generic : name, sign = full + "(" + with; if (name.StartsWith("get_") || name.StartsWith("set_")) name = full = name.Substring(4); foreach (var e in list) { int k = e.IndexOf('('); if (k < 0 ? e == full || e == name : sign.StartsWith(e, StringComparison.Ordinal)) return true; } return false;
    }

    static int Main(string[] files)
    {
        var known = new HashSet<string>(); using (var pe = new PEReader(File.OpenRead(Path.Combine(Path.GetDirectoryName(typeof(object).Assembly.Location), "netstandard.dll")))) { var r = pe.GetMetadataReader(); foreach (var h in r.ExportedTypes) { var t = r.GetExportedType(h); if (t.Implementation.Kind == HandleKind.AssemblyReference) known.Add(r.GetString(t.Namespace) + "." + r.GetString(t.Name)); } }
        var said = new SortedSet<string>(StringComparer.Ordinal); foreach (var f in files) Look(f, known, said); foreach (var s in said) Console.WriteLine(s); return said.Count > 0 ? 1 : 0;
    }

    static readonly Dictionary<int, OperandType> codes = typeof(OpCodes).GetFields().Select(f => f.GetValue(null)).OfType<OpCode>().ToDictionary(o => (int)(ushort)o.Value, o => o.OperandType);
    static void Look(string file, HashSet<string> known, SortedSet<string> said)
    {
        using var pe = new PEReader(File.OpenRead(file)); var r = pe.GetMetadataReader(); var names = new Names(r); var bad = new Dictionary<int, string>();
        bool System(AssemblyReferenceHandle a) { var n = r.GetString(r.GetAssemblyReference(a).Name); return n.StartsWith("System") || n == "netstandard" || n == "mscorlib" || n.StartsWith("Microsoft."); }
        bool Ours(TypeReferenceHandle h, out string full) { var t = r.GetTypeReference(h); full = null; while (t.ResolutionScope.Kind == HandleKind.TypeReference) t = r.GetTypeReference((TypeReferenceHandle)t.ResolutionScope); if (t.ResolutionScope.Kind != HandleKind.AssemblyReference || !System((AssemblyReferenceHandle)t.ResolutionScope)) return false; full = r.GetString(t.Namespace) + "." + r.GetString(t.Name); return true; }
        var types = new Dictionary<int, string>(); foreach (var h in r.TypeReferences) if (Ours(h, out var n) && !known.Contains(n) && !own.Contains(n)) types[MetadataTokens.GetToken(h)] = bad[MetadataTokens.GetToken(h)] = n;
        foreach (var h in r.MemberReferences)
        {
            var m = r.GetMemberReference(h); string type = null, name = r.GetString(m.Name); int token = MetadataTokens.GetToken(h); if (m.Parent.Kind == HandleKind.TypeReference) { if (!Ours((TypeReferenceHandle)m.Parent, out type)) continue; } else if (m.Parent.Kind == HandleKind.TypeSpecification) { var b = r.GetBlobReader(r.GetTypeSpecification((TypeSpecificationHandle)m.Parent).Signature); if (b.ReadByte() != 0x15) continue; b.ReadByte(); var inner = b.ReadTypeHandle(); if (inner.Kind != HandleKind.TypeReference || !Ours((TypeReferenceHandle)inner, out type)) continue; } else continue;
            string with = ""; int generic = 0; if (m.GetKind() == MemberReferenceKind.Method) { var s = m.DecodeMethodSignature(names, null); with = string.Join(",", s.ParameterTypes) + ")"; generic = s.GenericParameterCount; }
            if (!known.Contains(type)) { if (!own.Contains(type)) bad[token] = type + (name == ".ctor" ? "" : "." + name); continue; } if (newer.TryGetValue(type, out var no) && Fits(no, name, generic, with) || only.TryGetValue(type, out var yes) && !Fits(yes, name, generic, with)) bad[token] = type + "." + name.Replace("get_", "").Replace("set_", "") + (m.GetKind() == MemberReferenceKind.Method && !name.StartsWith("get_") ? "(" + with : "");
        }
        if (bad.Count == 0) return; var left = new HashSet<string>(types.Values); string pdb = Path.ChangeExtension(file, ".pdb"); using var prov = File.Exists(pdb) ? MetadataReaderProvider.FromPortablePdbStream(File.OpenRead(pdb)) : null; var lines = prov?.GetMetadataReader(); void Say(string where, string what) { said.Add(where + ": error NS21: " + what + " is not in .NET Standard 2.1, Unity does not know it"); foreach (var t in left.Where(t => what.StartsWith(t)).ToArray()) left.Remove(t); }
        foreach (var h in r.MethodDefinitions)
        {
            var m = r.GetMethodDefinition(h); if (m.RelativeVirtualAddress == 0) continue; var il = pe.GetMethodBody(m.RelativeVirtualAddress).GetILReader(); string Where(int at) { if (lines != null) { var best = default(SequencePoint); bool any = false; foreach (var q in lines.GetMethodDebugInformation(h).GetSequencePoints()) if (!q.IsHidden && (q.Offset <= at || !any)) { best = q; any = true; } if (any) return lines.GetString(lines.GetDocument(best.Document).Name) + "(" + best.StartLine + "," + best.StartColumn + ")"; } var t = r.GetTypeDefinition(m.GetDeclaringType()); return Path.GetFileName(file) + " " + r.GetString(t.Name) + "." + r.GetString(m.Name); }
            while (il.RemainingBytes > 0)
            {
                int at = il.Offset, op = il.ReadByte(); if (op == 0xFE) op = 0xFE00 | il.ReadByte(); switch (codes[op])
                {
                    case OperandType.InlineNone: break; case OperandType.ShortInlineBrTarget: case OperandType.ShortInlineI: case OperandType.ShortInlineVar: il.ReadByte(); break; case OperandType.InlineVar: il.ReadInt16(); break; case OperandType.InlineI8: case OperandType.InlineR: il.ReadInt64(); break; case OperandType.InlineSwitch: { int n = il.ReadInt32(); il.Offset += n * 4; break; }
                    case OperandType.InlineMethod: case OperandType.InlineField: case OperandType.InlineType: case OperandType.InlineTok: { int token = il.ReadInt32(); var e = MetadataTokens.EntityHandle(token); if (e.Kind == HandleKind.MethodSpecification) token = MetadataTokens.GetToken(r.GetMethodSpecification((MethodSpecificationHandle)e).Method); if (bad.TryGetValue(token, out var what)) Say(Where(at), what); break; }
                    default: il.ReadInt32(); break;
                }
            }
        }
        // Types that no line of code calls: of fields, parameters, attributes, base types.
        foreach (var t in left.ToArray()) { string at = Path.GetFileName(file); foreach (var h in r.TypeDefinitions) { var d = r.GetTypeDefinition(h); foreach (var q in d.GetFields()) { var x = r.GetFieldDefinition(q); if (x.DecodeSignature(names, null).Contains(t.Substring(t.LastIndexOf('.') + 1))) at = Path.GetFileName(file) + " " + r.GetString(d.Name) + "." + r.GetString(x.Name); } foreach (var q in d.GetMethods()) { var x = r.GetMethodDefinition(q); var s = x.DecodeSignature(names, null); if (s.ParameterTypes.Append(s.ReturnType).Any(y => y.Contains(t.Substring(t.LastIndexOf('.') + 1)))) at = Path.GetFileName(file) + " " + r.GetString(d.Name) + "." + r.GetString(x.Name); } } Say(at, t + (t.EndsWith("IsExternalInit") ? " (\"init\" and records need it)" : "")); }
    }

    sealed class Names : ISignatureTypeProvider<string, object>
    {
        readonly MetadataReader r; public Names(MetadataReader r) => this.r = r;
        public string GetArrayType(string t, ArrayShape shape) => t + "[,]"; public string GetByReferenceType(string t) => t + "&"; public string GetFunctionPointerType(MethodSignature<string> s) => "fn"; public string GetGenericInstantiation(string t, ImmutableArray<string> a) => t.Split('`')[0] + "<" + string.Join(",", a) + ">"; public string GetGenericMethodParameter(object c, int i) => "!!" + i; public string GetGenericTypeParameter(object c, int i) => "!" + i; public string GetModifiedType(string m, string t, bool q) => t; public string GetPinnedType(string t) => t; public string GetPointerType(string t) => t + "*"; public string GetPrimitiveType(PrimitiveTypeCode c) => c.ToString(); public string GetSZArrayType(string t) => t + "[]";
        public string GetTypeFromDefinition(MetadataReader _, TypeDefinitionHandle h, byte k) => r.GetString(r.GetTypeDefinition(h).Name); public string GetTypeFromReference(MetadataReader _, TypeReferenceHandle h, byte k) => r.GetString(r.GetTypeReference(h).Name); public string GetTypeFromSpecification(MetadataReader _, object c, TypeSpecificationHandle h, byte k) => r.GetTypeSpecification(h).DecodeSignature(this, c);
    }
}
