// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using ILCompiler.DependencyAnalysis;
using ILCompiler.DependencyAnalysisFramework;
using Internal.Text;
using Internal.TypeSystem;
using Internal.TypeSystem.TypesDebugInfo;
using ObjectData = ILCompiler.DependencyAnalysis.ObjectNode.ObjectData;
using static ILCompiler.DependencyAnalysis.RelocType;

namespace ILCompiler.ObjectWriter
{
    public abstract partial class ObjectWriter
    {
        // Debugging
        private UserDefinedTypeDescriptor _userDefinedTypeDescriptor;

        private protected abstract void EmitUnwindInfo(
            SectionWriter sectionWriter,
            INodeWithCodeInfo nodeWithCodeInfo,
            Utf8String currentSymbolName);

        private protected uint GetVarTypeIndex(bool isStateMachineMoveNextMethod, DebugVarInfoMetadata debugVar)
        {
            uint typeIndex;
            try
            {
                if (isStateMachineMoveNextMethod && debugVar.DebugVarInfo.VarNumber == 0)
                {
                    typeIndex = _userDefinedTypeDescriptor.GetStateMachineThisVariableTypeIndex(debugVar.Type);
                    // FIXME
                    // varName = "locals";
                }
                else
                {
                    typeIndex = _userDefinedTypeDescriptor.GetVariableTypeIndex(debugVar.Type);
                }
            }
            catch (TypeSystemException)
            {
                typeIndex = 0; // T_NOTYPE
                // FIXME
                // Debug.Fail();
            }
            return typeIndex;
        }

        private protected abstract ITypesDebugInfoWriter CreateDebugInfoBuilder();

        private protected abstract void EmitDebugFunctionInfo(
            uint methodTypeIndex,
            Utf8String methodName,
            SymbolDefinition methodSymbol,
            INodeWithDebugInfo debugNode,
            IEnumerable<NativeSequencePoint> sequencePoints,
            bool hasSequencePoints);

        private protected virtual void EmitDebugThunkInfo(
            Utf8String methodName,
            SymbolDefinition methodSymbol,
            INodeWithDebugInfo debugNode,
            IEnumerable<NativeSequencePoint> sequencePoints)
        {
        }

        private protected abstract void EmitDebugSections(IDictionary<Utf8String, SymbolDefinition> definedSymbols);

        partial void EmitDebugInfo(List<(ObjectNode Node, Utf8String Name)> emittedNodes, Logger logger)
        {
            if (logger.IsVerbose)
                logger.LogMessage($"Emitting debug information");

            _userDefinedTypeDescriptor = new UserDefinedTypeDescriptor(CreateDebugInfoBuilder(), _nodeFactory);

            // Sequence points are decoded from symbol files on other threads; type indices are assigned here, in order.
            using OrderedPrefetcher<NativeSequencePoint[]> sequencePointPrefetcher = _parallelism != 1
                ? new OrderedPrefetcher<NativeSequencePoint[]>(emittedNodes.Count, i => GetSequencePointsConcurrently(emittedNodes[i].Node), PreparationThreadCount, maxItemsAhead: 64 * 1024)
                : null;

            for (int nodeIndex = 0; nodeIndex < emittedNodes.Count; nodeIndex++)
            {
                (ObjectNode node, Utf8String nodeName) = emittedNodes[nodeIndex];
                NativeSequencePoint[] preparedSequencePoints = sequencePointPrefetcher?.Get(nodeIndex);

                // Ensure any allocated MethodTables have debug info
                if (node is ConstructedEETypeNode methodTable)
                {
                    _userDefinedTypeDescriptor.GetTypeIndex(methodTable.Type, needsCompleteType: true);
                }

                if (node is INodeWithDebugInfo debugNode and ISymbolDefinitionNode symbolDefinitionNode)
                {
                    Utf8String methodName = nodeName.IsNull ? GetMangledName(symbolDefinitionNode) : nodeName;
                    if (_definedSymbols.TryGetValue(methodName, out var methodSymbol))
                    {
                        IEnumerable<NativeSequencePoint> sequencePoints = preparedSequencePoints ?? debugNode.GetNativeSequencePoints();
                        if (node is IMethodNode methodNode)
                        {
                            bool hasSequencePoints = sequencePoints.Any();
                            uint methodTypeIndex = hasSequencePoints ? _userDefinedTypeDescriptor.GetMethodFunctionIdTypeIndex(methodNode.Method) : 0;
                            EmitDebugFunctionInfo(methodTypeIndex, methodName, methodSymbol, debugNode, sequencePoints, hasSequencePoints);
                        }
                        else
                        {
                            EmitDebugThunkInfo(methodName, methodSymbol, debugNode, sequencePoints);
                        }
                    }
                }
            }

            // Ensure all fields associated with generated static bases have debug info
            foreach (MetadataType typeWithStaticBase in _nodeFactory.MetadataManager.GetTypesWithStaticBases())
            {
                _userDefinedTypeDescriptor.GetTypeIndex(typeWithStaticBase, needsCompleteType: true);
            }

            EmitDebugSections(_definedSymbols);
        }

        private static NativeSequencePoint[] GetSequencePointsConcurrently(ObjectNode node)
            => node is INodeWithDebugInfo debugNode and ISymbolDefinitionNode ? debugNode.GetNativeSequencePoints().ToArray() : null;

        private protected abstract void CreateEhSections();

        partial void PrepareForUnwindInfo() => CreateEhSections();

        partial void EmitUnwindInfoForNode(ObjectNode node, Utf8String currentSymbolName, SectionWriter sectionWriter)
        {
            if (node is INodeWithCodeInfo nodeWithCodeInfo)
            {
                EmitUnwindInfo(sectionWriter, nodeWithCodeInfo, currentSymbolName);
            }
        }

        partial void HandleControlFlowForRelocation(ISymbolNode relocTarget, Utf8String relocSymbolName)
        {
            if (relocTarget is IMethodNode or AssemblyStubNode or AddressTakenExternFunctionSymbolNode)
            {
                // For now consider all method symbols address taken.
                // We could restrict this in the future to those that are referenced from
                // reflection tables, EH tables, were actually address taken in code, or are referenced from vtables.
                EmitReferencedMethod(relocSymbolName);
            }
        }
    }
}
