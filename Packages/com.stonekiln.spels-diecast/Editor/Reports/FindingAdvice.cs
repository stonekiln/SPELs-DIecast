using System.Collections.Generic;

namespace DIecast.Editor.Reports
{
    /// <summary>
    /// ID ごとの「次にすること」1文。説明（なぜ止まるか）は Reference の errors に任せ、ここは操作だけを書く。
    /// 検査が出しうる ID だけを持つ。無い ID は null にして、読む側が URL へ進めるようにする。
    /// </summary>
    internal static class FindingAdvice
    {
        static readonly Dictionary<int, string> Advice = new()
        {
            { 1, "Run SPELs-DIecast > Rebuild open scenes (or MoldBatch.Rebuild in batch mode)." },
            { 4, "Select the Mold prefab and set Scope Type in the MoldMetadata Inspector." },
            { 6, "Choose a concrete, non-generic class that derives from LifetimeObject as the scope type." },
            { 10, "Run SPELs-DIecast > Rebuild open scenes so that MoldMetadata is added to the prefab." },
            { 11, "Rebuild, then check the overrides of the placed Mold in the scene." },
            { 12, "Select the placed Mold in the scene and fill in the argument in the MoldMetadata Inspector." },
            { 27, "Implement only one of IViewBindable and IViewUpdatable." },
            { 32, "Remove the type from the Factory arguments or [MoldArgument]. Inject LifecycleEventHub instead of passing it." },
            { 33, "Wrap each value in its own record or class so that every argument type is unique." },
            { 59, "Put [Mold] only on Factory<TDelegate> or PooledFactory<TDelegate> fields." },
            { 60, "Implement ILifetimeSpawner on the component that owns the Factory field." },
            { 61, "Make the Factory field a non-static, writable instance field." },
            { 62, "Add [Mold(\"path/of/mold\")] to the Factory field." },
            { 63, "Change the field type to Factory<TDelegate> or PooledFactory<TDelegate>." },
            { 64, "Use Action or Func with at most 3 parameters. Group more values in one record." },
            { 65, "Rename one of the fields." },
            { 66, "Correct the path in [Mold(...)], or move the prefab under the Mold folder. The path has no extension." },
            { 67, "Make the [MoldArgument] declarations of the scope type and the Factory type arguments the same set of types." },
            { 68, "Rename one of the Molds." },
            { 69, "Clear Root Lifetime Scope in VContainerSettings." },
            { 70, "Remove or restore the missing script." },
            { 71, "Move the nested prefab outside the Mold folder, or place it in the scene as its own Mold." },
            { 72, "Remove the LifetimeObject from the prefab and set it as the scope type in MoldMetadata." },
            { 74, "Save the scene." },
            { 75, "Apply the added component to the original prefab, or remove it from the instance." },
            { 112, "Reassign the reference in the Inspector, or clear it if it is not needed." },
            { 113, "Assign the reference if the component needs it. Ignore this if it is optional." },
            { 119, "Register one of them by hand in the scope's Register, or ignore this if neither needs to be resolved." }
        };

        internal static IEnumerable<int> Ids => Advice.Keys;

        internal static string For(int id) => Advice.TryGetValue(id, out string text) ? text : null;
    }
}
