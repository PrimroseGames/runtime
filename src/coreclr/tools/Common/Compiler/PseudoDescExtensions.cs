// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections.Generic;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;

using Internal.TypeSystem;
using Internal.TypeSystem.Ecma;

using Debug = System.Diagnostics.Debug;

namespace ILCompiler
{
    public static class PseudoDescExtensions
    {
        // Each lookup used to walk every property or event of the type and decode its accessors.
        private static readonly ConditionalWeakTable<EcmaType, Dictionary<MethodDefinitionHandle, PropertyDefinitionHandle>> s_propertyAccessors = new();
        private static readonly ConditionalWeakTable<EcmaType, Dictionary<MethodDefinitionHandle, EventDefinitionHandle>> s_eventAccessors = new();

        public static PropertyPseudoDesc GetPropertyForAccessor(this MethodDesc accessor)
        {
            if (!accessor.IsSpecialName || accessor.GetTypicalMethodDefinition() is not EcmaMethod ecmaAccessor)
                return null;

            var type = ecmaAccessor.OwningType;
            var accessors = s_propertyAccessors.GetValue(type, BuildPropertyAccessors);
            return accessors.TryGetValue(ecmaAccessor.Handle, out PropertyDefinitionHandle propertyHandle)
                ? new PropertyPseudoDesc(type, propertyHandle)
                : null;
        }

        public static EventPseudoDesc GetEventForAccessor(this MethodDesc accessor)
        {
            if (!accessor.IsSpecialName || accessor.GetTypicalMethodDefinition() is not EcmaMethod ecmaAccessor)
                return null;

            var type = ecmaAccessor.OwningType;
            var accessors = s_eventAccessors.GetValue(type, BuildEventAccessors);
            return accessors.TryGetValue(ecmaAccessor.Handle, out EventDefinitionHandle eventHandle)
                ? new EventPseudoDesc(type, eventHandle)
                : null;
        }

        // An accessor claimed twice maps to the first property or event in metadata order.
        private static Dictionary<MethodDefinitionHandle, PropertyDefinitionHandle> BuildPropertyAccessors(EcmaType type)
        {
            var map = new Dictionary<MethodDefinitionHandle, PropertyDefinitionHandle>();
            var reader = type.MetadataReader;
            foreach (var propertyHandle in reader.GetTypeDefinition(type.Handle).GetProperties())
            {
                var accessors = reader.GetPropertyDefinition(propertyHandle).GetAccessors();
                if (!accessors.Getter.IsNil)
                    map.TryAdd(accessors.Getter, propertyHandle);
                if (!accessors.Setter.IsNil)
                    map.TryAdd(accessors.Setter, propertyHandle);
            }
            return map;
        }

        private static Dictionary<MethodDefinitionHandle, EventDefinitionHandle> BuildEventAccessors(EcmaType type)
        {
            var map = new Dictionary<MethodDefinitionHandle, EventDefinitionHandle>();
            var reader = type.MetadataReader;
            foreach (var eventHandle in reader.GetTypeDefinition(type.Handle).GetEvents())
            {
                var accessors = reader.GetEventDefinition(eventHandle).GetAccessors();
                if (!accessors.Adder.IsNil)
                    map.TryAdd(accessors.Adder, eventHandle);
                if (!accessors.Remover.IsNil)
                    map.TryAdd(accessors.Remover, eventHandle);
                if (!accessors.Raiser.IsNil)
                    map.TryAdd(accessors.Raiser, eventHandle);
            }
            return map;
        }
    }
}
