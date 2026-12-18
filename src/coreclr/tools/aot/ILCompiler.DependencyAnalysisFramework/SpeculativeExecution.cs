// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System;
using System.Collections.Generic;

namespace ILCompiler.DependencyAnalysisFramework
{
    /// <summary>
    /// Holds the side effects of a dependency computation that runs on a worker thread ahead of the
    /// dependency walk. The walk applies them, in order, when it reaches the node.
    /// </summary>
    public static class SpeculativeExecution
    {
        [ThreadStatic]
        private static bool t_active;

        [ThreadStatic]
        private static List<Action> t_deferred;

        /// <summary>
        /// True on a thread that is computing dependencies ahead of the walk.
        /// </summary>
        public static bool IsActive => t_active;

        /// <summary>
        /// Queues an action for the walk to run when it reaches the node being computed.
        /// </summary>
        public static void Defer(Action action)
        {
            (t_deferred ??= new List<Action>()).Add(action);
        }

        /// <summary>
        /// Gives up on the computation; the walk computes the node itself when it reaches it.
        /// </summary>
        public static void Abandon() => throw new SpeculationAbandonedException();

        internal static void Begin()
        {
            t_active = true;
            t_deferred = null;
        }

        internal static List<Action> TakeDeferred()
        {
            List<Action> result = t_deferred;
            t_deferred = null;
            return result;
        }

        internal static void End()
        {
            t_active = false;
            t_deferred = null;
        }

        private sealed class SpeculationAbandonedException : Exception
        {
        }
    }
}
