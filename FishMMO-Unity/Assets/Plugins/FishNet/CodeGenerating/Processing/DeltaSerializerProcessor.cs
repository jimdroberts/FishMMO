using FishNet.CodeGenerating.Extension;
using FishNet.CodeGenerating.Helping;
using FishNet.CodeGenerating.Helping.Extension;
using FishNet.CodeGenerating.ILCore;
using FishNet.Serializing;
using MonoFN.Cecil;
using MonoFN.Cecil.Cil;
using MonoFN.Cecil.Rocks;
using MonoFN.Collections.Generic;
using System;
using System.Collections.Generic;

namespace FishNet.CodeGenerating.Processing
{
    // FISHMMO EDIT: (upstream PR feat/delta-serializer-codegen) new file.
    /// <summary>
    /// Registers delta serializers marked with <see cref="DefaultDeltaWriterAttribute" /> and <see cref="DefaultDeltaReaderAttribute" />
    /// with <see cref="GenericDeltaWriter{T}" /> and <see cref="GenericDeltaReader{T}" />, from the generated InitializeOnce methods.
    /// </summary>
    /// <remarks>
    /// A declared delta writer is a static method <c>bool Method(Writer writer, T prev, T next, DeltaSerializerOption option)</c>
    /// and a declared delta reader is a static method <c>T Method(Reader reader, T prev)</c>. Either may be an extension method.
    /// Both must be public or internal, as must the types declaring them, because the registration is made from generated code.
    /// FishNet's own delta methods on <see cref="Writer" /> and <see cref="Reader" /> are instance methods, so they are registered
    /// through static wrappers generated in FishNet.Runtime, the same way built-in regular serializers are.
    /// </remarks>
    internal class DeltaSerializerProcessor : CodegenBase
    {
        #region Const.
        /// <summary>
        /// Prefix for the static wrappers generated around FishNet's instanced delta methods.
        /// Must not start with a generated serializer prefix: GenericDeltaWriter and GenericDeltaReader treat those as replaceable.
        /// </summary>
        internal const string INSTANCED_DELTA_EXTENSION_PREFIX = "InstancedDeltaExtension___";
        #endregion

        #region Private.
        private TypeReference _genericDeltaWriterTypeRef;
        private TypeReference _genericDeltaReaderTypeRef;
        private MethodReference _genericDeltaWriterSetWriteMethodRef;
        private MethodReference _genericDeltaReaderSetReadMethodRef;
        private TypeReference _funcT5TypeRef;
        private MethodReference _funcT5ConstructorMethodRef;
        private TypeReference _funcT3TypeRef;
        private MethodReference _funcT3ConstructorMethodRef;
        private TypeReference _deltaSerializerOptionTypeRef;
        /// <summary>
        /// Full names of types which a delta writer has been registered for in this assembly, and the method registered.
        /// </summary>
        private readonly Dictionary<string, MethodDefinition> _registeredWriters = new();
        /// <summary>
        /// Full names of types which a delta reader has been registered for in this assembly, and the method registered.
        /// </summary>
        private readonly Dictionary<string, MethodDefinition> _registeredReaders = new();
        #endregion

        public override bool ImportReferences()
        {
            _genericDeltaWriterTypeRef = ImportReference(typeof(GenericDeltaWriter<>));
            _genericDeltaReaderTypeRef = ImportReference(typeof(GenericDeltaReader<>));
            _genericDeltaWriterSetWriteMethodRef = ImportReference(_genericDeltaWriterTypeRef.CachedResolve(Session).GetMethod(nameof(GenericDeltaWriter<int>.SetWrite)));
            _genericDeltaReaderSetReadMethodRef = ImportReference(_genericDeltaReaderTypeRef.CachedResolve(Session).GetMethod(nameof(GenericDeltaReader<int>.SetRead)));

            _funcT5TypeRef = ImportReference(typeof(Func<,,,,>));
            _funcT5ConstructorMethodRef = ImportReference(typeof(Func<,,,,>).GetConstructors()[0]);
            _funcT3TypeRef = ImportReference(typeof(Func<,,>));
            _funcT3ConstructorMethodRef = ImportReference(typeof(Func<,,>).GetConstructors()[0]);

            _deltaSerializerOptionTypeRef = ImportReference(typeof(DeltaSerializerOption));

            return true;
        }

        /// <summary>
        /// Registers FishNet's built-in delta serializers when processing FishNet.Runtime, and declared delta serializers in any assembly.
        /// Must run after <see cref="WriterProcessor.Process" /> and <see cref="ReaderProcessor.Process" />, which create the InitializeOnce methods,
        /// and is run after the regular serializers are registered so the delta registrations come last in InitializeOnce.
        /// </summary>
        /// <returns>True if the assembly was modified.</returns>
        internal bool Process()
        {
            bool modified = false;

            if (FishNetILPP.IsFishNetAssembly(Session))
                modified |= RegisterBuiltInDeltaSerializers();

            List<TypeDefinition> typeDefs = new();
            foreach (TypeDefinition td in Module.Types)
                AddTypeAndNested(td, typeDefs);

            GeneralHelper gh = GetClass<GeneralHelper>();
            foreach (TypeDefinition td in typeDefs)
            {
                if (gh.HasExcludeSerializationAttribute(td))
                    continue;

                foreach (MethodDefinition md in td.Methods)
                {
                    bool isWriter = md.HasCustomAttribute<DefaultDeltaWriterAttribute>();
                    bool isReader = md.HasCustomAttribute<DefaultDeltaReaderAttribute>();
                    if (!isWriter && !isReader)
                        continue;
                    // FishNet's own delta methods are instanced and registered through wrappers above.
                    if (!md.IsStatic && FishNetILPP.IsFishNetAssembly(Session) && IsBuiltInSerializerType(td))
                        continue;
                    if (gh.HasNotSerializableAttribute(md))
                        continue;

                    if (isWriter && isReader)
                    {
                        LogError($"Method {md.FullName} cannot be both a delta writer and a delta reader.");
                        continue;
                    }

                    if (isWriter)
                        modified |= TryRegisterDeclaredWriter(md);
                    else
                        modified |= TryRegisterDeclaredReader(md);
                }
            }

            return modified;

            static void AddTypeAndNested(TypeDefinition td, List<TypeDefinition> result)
            {
                result.Add(td);
                foreach (TypeDefinition nestedTd in td.NestedTypes)
                    AddTypeAndNested(nestedTd, result);
            }
        }

        #region Declared.
        /// <summary>
        /// Validates and registers a static delta writer: bool Method(Writer writer, T prev, T next, DeltaSerializerOption option).
        /// </summary>
        private bool TryRegisterDeclaredWriter(MethodDefinition md)
        {
            const string expected = "bool Method(Writer writer, T prev, T next, DeltaSerializerOption option)";
            if (!ValidateDeclaredMethod(md, "delta writer", expected))
                return false;

            WriterImports wi = GetClass<WriterImports>();
            if (md.ReturnType.FullName != Module.TypeSystem.Boolean.FullName || md.Parameters.Count != 4 || md.Parameters[0].ParameterType.FullName != wi.Writer_TypeRef.FullName || md.Parameters[3].ParameterType.FullName != _deltaSerializerOptionTypeRef.FullName)
            {
                LogError($"Delta writer {md.FullName} must have the signature {expected}.");
                return false;
            }

            TypeReference dataTypeRef = md.Parameters[1].ParameterType;
            if (md.Parameters[2].ParameterType.FullName != dataTypeRef.FullName)
            {
                LogError($"Delta writer {md.FullName} must take the previous and next values as the same type. Expected signature is {expected}.");
                return false;
            }

            if (!ValidateDataType(md, dataTypeRef, "delta writer"))
                return false;

            return RegisterWriter(md, dataTypeRef);
        }

        /// <summary>
        /// Validates and registers a static delta reader: T Method(Reader reader, T prev).
        /// </summary>
        private bool TryRegisterDeclaredReader(MethodDefinition md)
        {
            const string expected = "T Method(Reader reader, T prev)";
            if (!ValidateDeclaredMethod(md, "delta reader", expected))
                return false;

            ReaderImports ri = GetClass<ReaderImports>();
            if (md.Parameters.Count != 2 || md.Parameters[0].ParameterType.FullName != ri.Reader_TypeRef.FullName)
            {
                LogError($"Delta reader {md.FullName} must have the signature {expected}.");
                return false;
            }

            TypeReference dataTypeRef = md.Parameters[1].ParameterType;
            if (md.ReturnType.FullName != dataTypeRef.FullName)
            {
                LogError($"Delta reader {md.FullName} must return the same type as its previous value parameter. Expected signature is {expected}.");
                return false;
            }

            if (!ValidateDataType(md, dataTypeRef, "delta reader"))
                return false;

            return RegisterReader(md, dataTypeRef);
        }

        /// <summary>
        /// Checks what every declared delta serializer must be, whatever its kind.
        /// </summary>
        private bool ValidateDeclaredMethod(MethodDefinition md, string kind, string expectedSignature)
        {
            if (!md.IsStatic)
            {
                LogError($"The {kind} {md.FullName} must be static. Expected signature is static {expectedSignature}.");
                return false;
            }

            if (md.HasGenericParameters)
            {
                LogError($"The {kind} {md.FullName} cannot be a generic method.");
                return false;
            }

            if (!IsAccessibleFromGeneratedCode(md))
            {
                LogError($"The {kind} {md.FullName} must be public or internal, and so must every type declaring it, because generated code registers it.");
                return false;
            }

            foreach (ParameterDefinition pd in md.Parameters)
            {
                if (pd.ParameterType.IsByReference)
                {
                    LogError($"The {kind} {md.FullName} cannot take parameter {pd.Name} by reference. Expected signature is {expectedSignature}.");
                    return false;
                }
            }

            return true;
        }

        /// <summary>
        /// Checks the type a delta serializer is for.
        /// </summary>
        private bool ValidateDataType(MethodDefinition md, TypeReference dataTypeRef, string kind)
        {
            if (dataTypeRef.ContainsGenericParameter)
            {
                LogError($"The {kind} {md.FullName} must be for a closed type, not {dataTypeRef.FullName}.");
                return false;
            }

            return true;
        }

        /// <summary>
        /// True if generated code in the same assembly may take the address of md.
        /// </summary>
        private static bool IsAccessibleFromGeneratedCode(MethodDefinition md)
        {
            if (!md.IsPublic && !md.IsAssembly && !md.IsFamilyOrAssembly)
                return false;

            for (TypeDefinition td = md.DeclaringType; td != null && td.IsNested; td = td.DeclaringType)
            {
                if (!td.IsNestedPublic && !td.IsNestedAssembly && !td.IsNestedFamilyOrAssembly)
                    return false;
            }

            return true;
        }
        #endregion

        #region Built-in.
        /// <summary>
        /// True if td is Writer or Reader, whose instanced delta methods are FishNet's built-in delta serializers.
        /// </summary>
        private bool IsBuiltInSerializerType(TypeDefinition td) => td.FullName == typeof(Writer).FullName || td.FullName == typeof(Reader).FullName;

        /// <summary>
        /// Creates static wrappers for the delta methods on Writer and Reader marked as defaults, and registers them.
        /// </summary>
        private bool RegisterBuiltInDeltaSerializers()
        {
            bool modified = false;

            TypeDefinition writerTd = Module.GetType(typeof(Writer).FullName);
            TypeDefinition readerTd = Module.GetType(typeof(Reader).FullName);
            if (writerTd == null || readerTd == null)
            {
                LogError($"Could not find {typeof(Writer).FullName} or {typeof(Reader).FullName} in {Module.Name}.");
                return false;
            }

            foreach (MethodDefinition md in writerTd.Methods)
            {
                if (md.HasCustomAttribute<DefaultDeltaWriterAttribute>())
                    modified |= TryRegisterBuiltInWriter(md);
            }

            foreach (MethodDefinition md in readerTd.Methods)
            {
                if (md.HasCustomAttribute<DefaultDeltaReaderAttribute>())
                    modified |= TryRegisterBuiltInReader(md);
            }

            return modified;
        }

        /// <summary>
        /// Wraps and registers an instanced writer: bool Method(T valueA, T valueB, [optional parameters,] DeltaSerializerOption option).
        /// Optional parameters are passed their default values.
        /// </summary>
        private bool TryRegisterBuiltInWriter(MethodDefinition instancedMd)
        {
            if (!ValidateBuiltInMethod(instancedMd, "delta writer"))
                return false;

            Collection<ParameterDefinition> parameters = instancedMd.Parameters;
            if (instancedMd.ReturnType.FullName != Module.TypeSystem.Boolean.FullName || parameters.Count < 3 || parameters[0].ParameterType.FullName != parameters[1].ParameterType.FullName)
            {
                LogError($"Built-in delta writer {instancedMd.FullName} must return bool and take the previous and next values first, as the same type.");
                return false;
            }

            int optionIndex = -1;
            for (int i = 2; i < parameters.Count; i++)
            {
                if (parameters[i].ParameterType.FullName == _deltaSerializerOptionTypeRef.FullName)
                {
                    if (optionIndex != -1)
                    {
                        LogError($"Built-in delta writer {instancedMd.FullName} must take one {nameof(DeltaSerializerOption)}.");
                        return false;
                    }

                    optionIndex = i;
                }
            }

            if (optionIndex == -1)
            {
                LogError($"Built-in delta writer {instancedMd.FullName} must take a {nameof(DeltaSerializerOption)}.");
                return false;
            }

            // Default values first, so a parameter codegen cannot pass leaves no half-built wrapper behind.
            Instruction[] defaultValueInstructions = new Instruction[parameters.Count];
            for (int i = 2; i < parameters.Count; i++)
            {
                if (i != optionIndex && !TryCreateDefaultValueInstruction(instancedMd, parameters[i], out defaultValueInstructions[i]))
                    return false;
            }

            TypeReference dataTypeRef = ImportReference(parameters[0].ParameterType);
            GeneralHelper gh = GetClass<GeneralHelper>();
            WriterProcessor wp = GetClass<WriterProcessor>();
            WriterImports wi = GetClass<WriterImports>();

            MethodDefinition wrapperMd = new($"{INSTANCED_DELTA_EXTENSION_PREFIX}{instancedMd.Name}", WriterProcessor.GENERATED_METHOD_ATTRIBUTES, Module.TypeSystem.Boolean);
            ParameterDefinition writerPd = gh.CreateParameter(wrapperMd, wi.Writer_TypeRef, "writer");
            ParameterDefinition prevPd = gh.CreateParameter(wrapperMd, dataTypeRef, "prev");
            ParameterDefinition nextPd = gh.CreateParameter(wrapperMd, dataTypeRef, "next");
            ParameterDefinition optionPd = gh.CreateParameter(wrapperMd, _deltaSerializerOptionTypeRef, "option");
            wp.GeneratedWriterClassTypeDef.Methods.Add(wrapperMd);

            ILProcessor processor = wrapperMd.Body.GetILProcessor();
            processor.Emit(OpCodes.Ldarg, writerPd);
            processor.Emit(OpCodes.Ldarg, prevPd);
            processor.Emit(OpCodes.Ldarg, nextPd);
            for (int i = 2; i < parameters.Count; i++)
            {
                if (i == optionIndex)
                    processor.Emit(OpCodes.Ldarg, optionPd);
                else
                    processor.Append(defaultValueInstructions[i]);
            }

            MethodReference instancedMr = ImportReference(instancedMd);
            processor.Emit(instancedMr.GetCallOpCode(Session), instancedMr);
            processor.Emit(OpCodes.Ret);

            return RegisterWriter(wrapperMd, dataTypeRef, instancedMd);
        }

        /// <summary>
        /// Wraps and registers an instanced reader: T Method(T valueA[, optional parameters]).
        /// Optional parameters are passed their default values.
        /// </summary>
        private bool TryRegisterBuiltInReader(MethodDefinition instancedMd)
        {
            if (!ValidateBuiltInMethod(instancedMd, "delta reader"))
                return false;

            Collection<ParameterDefinition> parameters = instancedMd.Parameters;
            if (parameters.Count < 1 || instancedMd.ReturnType.FullName != parameters[0].ParameterType.FullName)
            {
                LogError($"Built-in delta reader {instancedMd.FullName} must take the previous value first and return the same type.");
                return false;
            }

            // Default values first, so a parameter codegen cannot pass leaves no half-built wrapper behind.
            Instruction[] defaultValueInstructions = new Instruction[parameters.Count];
            for (int i = 1; i < parameters.Count; i++)
            {
                if (!TryCreateDefaultValueInstruction(instancedMd, parameters[i], out defaultValueInstructions[i]))
                    return false;
            }

            TypeReference dataTypeRef = ImportReference(parameters[0].ParameterType);
            GeneralHelper gh = GetClass<GeneralHelper>();
            ReaderProcessor rp = GetClass<ReaderProcessor>();
            ReaderImports ri = GetClass<ReaderImports>();

            MethodDefinition wrapperMd = new($"{INSTANCED_DELTA_EXTENSION_PREFIX}{instancedMd.Name}", WriterProcessor.GENERATED_METHOD_ATTRIBUTES, dataTypeRef);
            ParameterDefinition readerPd = gh.CreateParameter(wrapperMd, ri.Reader_TypeRef, "reader");
            ParameterDefinition prevPd = gh.CreateParameter(wrapperMd, dataTypeRef, "prev");
            rp.GeneratedReader_TypeDef.Methods.Add(wrapperMd);

            ILProcessor processor = wrapperMd.Body.GetILProcessor();
            processor.Emit(OpCodes.Ldarg, readerPd);
            processor.Emit(OpCodes.Ldarg, prevPd);
            for (int i = 1; i < parameters.Count; i++)
                processor.Append(defaultValueInstructions[i]);

            MethodReference instancedMr = ImportReference(instancedMd);
            processor.Emit(instancedMr.GetCallOpCode(Session), instancedMr);
            processor.Emit(OpCodes.Ret);

            return RegisterReader(wrapperMd, dataTypeRef, instancedMd);
        }

        /// <summary>
        /// Checks what every built-in delta serializer must be, whatever its kind.
        /// </summary>
        private bool ValidateBuiltInMethod(MethodDefinition md, string kind)
        {
            if (md.IsStatic || !md.IsPublic || md.HasGenericParameters)
            {
                LogError($"Built-in {kind} {md.FullName} must be a public, non-generic instance method.");
                return false;
            }

            foreach (ParameterDefinition pd in md.Parameters)
            {
                if (pd.ParameterType.IsByReference)
                {
                    LogError($"Built-in {kind} {md.FullName} cannot take parameter {pd.Name} by reference.");
                    return false;
                }
            }

            return ValidateDataType(md, md.Parameters.Count > 0 ? md.Parameters[0].ParameterType : md.ReturnType, kind);
        }

        /// <summary>
        /// Creates the instruction which loads the default value of an optional parameter.
        /// </summary>
        private bool TryCreateDefaultValueInstruction(MethodDefinition md, ParameterDefinition pd, out Instruction instruction)
        {
            instruction = null;
            if (!pd.HasConstant)
            {
                LogError($"Parameter {pd.Name} of built-in delta serializer {md.FullName} must have a default value, because the registered delegate cannot pass it.");
                return false;
            }

            instruction = pd.Constant switch
            {
                null when !pd.ParameterType.IsValueType => Instruction.Create(OpCodes.Ldnull),
                bool value => Instruction.Create(OpCodes.Ldc_I4, value ? 1 : 0),
                sbyte value => Instruction.Create(OpCodes.Ldc_I4, value),
                byte value => Instruction.Create(OpCodes.Ldc_I4, value),
                short value => Instruction.Create(OpCodes.Ldc_I4, value),
                ushort value => Instruction.Create(OpCodes.Ldc_I4, value),
                char value => Instruction.Create(OpCodes.Ldc_I4, value),
                int value => Instruction.Create(OpCodes.Ldc_I4, value),
                uint value => Instruction.Create(OpCodes.Ldc_I4, unchecked((int)value)),
                long value => Instruction.Create(OpCodes.Ldc_I8, value),
                ulong value => Instruction.Create(OpCodes.Ldc_I8, unchecked((long)value)),
                float value => Instruction.Create(OpCodes.Ldc_R4, value),
                double value => Instruction.Create(OpCodes.Ldc_R8, value),
                _ => null
            };

            if (instruction == null)
            {
                LogError($"Parameter {pd.Name} of built-in delta serializer {md.FullName} has a default value codegen cannot pass.");
                return false;
            }

            return true;
        }
        #endregion

        #region Registration.
        /// <summary>
        /// Adds GenericDeltaWriter&lt;T&gt;.SetWrite(method) to the generated writers' InitializeOnce.
        /// </summary>
        /// <param name = "source">Method the registration was declared by, for messages. Defaults to methodDef.</param>
        private bool RegisterWriter(MethodDefinition methodDef, TypeReference dataTypeRef, MethodDefinition source = null)
        {
            source ??= methodDef;
            string key = dataTypeRef.FullName;
            if (_registeredWriters.TryGetValue(key, out MethodDefinition existing))
            {
                LogError($"Type {key} has more than one delta writer in {Module.Name}: {existing.FullName} and {source.FullName}.");
                return false;
            }

            _registeredWriters.Add(key, source);

            WriterImports wi = GetClass<WriterImports>();
            TypeReference importedDataTypeRef = ImportReference(dataTypeRef);
            GenericInstanceType funcGit = _funcT5TypeRef.MakeGenericInstanceType(wi.Writer_TypeRef, importedDataTypeRef, importedDataTypeRef, _deltaSerializerOptionTypeRef, Module.TypeSystem.Boolean);
            GenericInstanceType hostGit = _genericDeltaWriterTypeRef.MakeGenericInstanceType(importedDataTypeRef);

            EmitRegistration(GetClass<WriterProcessor>().GeneratedWriterOnLoadMethodDef, methodDef, _funcT5ConstructorMethodRef.MakeHostInstanceGeneric(Session, funcGit), _genericDeltaWriterSetWriteMethodRef.MakeHostInstanceGeneric(Session, hostGit));
            return true;
        }

        /// <summary>
        /// Adds GenericDeltaReader&lt;T&gt;.SetRead(method) to the generated readers' InitializeOnce.
        /// </summary>
        /// <param name = "source">Method the registration was declared by, for messages. Defaults to methodDef.</param>
        private bool RegisterReader(MethodDefinition methodDef, TypeReference dataTypeRef, MethodDefinition source = null)
        {
            source ??= methodDef;
            string key = dataTypeRef.FullName;
            if (_registeredReaders.TryGetValue(key, out MethodDefinition existing))
            {
                LogError($"Type {key} has more than one delta reader in {Module.Name}: {existing.FullName} and {source.FullName}.");
                return false;
            }

            _registeredReaders.Add(key, source);

            ReaderImports ri = GetClass<ReaderImports>();
            TypeReference importedDataTypeRef = ImportReference(dataTypeRef);
            GenericInstanceType funcGit = _funcT3TypeRef.MakeGenericInstanceType(ri.Reader_TypeRef, importedDataTypeRef, importedDataTypeRef);
            GenericInstanceType hostGit = _genericDeltaReaderTypeRef.MakeGenericInstanceType(importedDataTypeRef);

            EmitRegistration(GetClass<ReaderProcessor>().GeneratedReader_OnLoad_MethodDef, methodDef, _funcT3ConstructorMethodRef.MakeHostInstanceGeneric(Session, funcGit), _genericDeltaReaderSetReadMethodRef.MakeHostInstanceGeneric(Session, hostGit));
            return true;
        }

        /// <summary>
        /// Appends 'setter(new Func(methodDef))' to an InitializeOnce method, keeping its final return last.
        /// </summary>
        private void EmitRegistration(MethodDefinition initializeOnceMd, MethodDefinition methodDef, MethodReference funcConstructorMr, MethodReference setterMr)
        {
            Collection<Instruction> instructions = initializeOnceMd.Body.Instructions;
            if (instructions.Count != 0 && instructions[instructions.Count - 1].OpCode == OpCodes.Ret)
                instructions.RemoveAt(instructions.Count - 1);

            ILProcessor processor = initializeOnceMd.Body.GetILProcessor();
            processor.Emit(OpCodes.Ldnull);
            processor.Emit(OpCodes.Ldftn, ImportReference(methodDef));
            processor.Emit(OpCodes.Newobj, funcConstructorMr);
            processor.Emit(OpCodes.Call, setterMr);
            processor.Emit(OpCodes.Ret);
        }
        #endregion
    }
}
