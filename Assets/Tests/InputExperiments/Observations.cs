using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DIecast.Tests.InputExperiments
{
    /// <summary>
    /// 実験の観測結果を Console と Temp/input-experiments.txt の両方へ書く。
    /// 仕様がまだ決まっていない挙動を測るので、観測値そのものは検査しない（テストは例外が出なければ通る）。
    /// </summary>
    static class Observations
    {
        static string OutputPath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Temp", "input-experiments.txt"));

        internal static void Write(string key, object value)
        {
            string line = "[InputExp] " + key + ": " + value;
            Debug.Log(line);
            try { File.AppendAllText(OutputPath, line + Environment.NewLine); }
            catch (Exception exception) { Debug.LogWarning("観測結果をファイルへ書けませんでした: " + exception.Message); }
        }
    }

    /// <summary>Action の started / performed / canceled を、通知された順序つきで数える。</summary>
    sealed class PhaseCounter
    {
        public int Started, Performed, Canceled;
        public readonly List<string> Order = new();

        public PhaseCounter Attach(InputAction action)
        {
            action.started += _ => { Started++; Order.Add("started"); };
            action.performed += _ => { Performed++; Order.Add("performed"); };
            action.canceled += _ => { Canceled++; Order.Add("canceled"); };
            return this;
        }

        public override string ToString() => $"started={Started} performed={Performed} canceled={Canceled} order=[{string.Join(",", Order)}]";
    }
}
