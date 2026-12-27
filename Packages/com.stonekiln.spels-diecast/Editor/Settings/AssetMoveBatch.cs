using System;
using System.Collections.Generic;
using System.Linq;
using DIecast.Scopes.Messages;

namespace DIecast.Editor.Settings
{
    /// <summary>
    /// 複数の資産の移動と、それに続く確定（設定の保存）を、全部できたか、何も変わらないかのどちらかにする。
    /// 途中で止まると、シーンが参照するカタログが新旧の場所に分かれ、次の事前生成が重複したカタログを作るため。
    /// AssetDatabase は引数で受け取り、Unity が無くても失敗の経路を試験できるようにする。
    /// </summary>
    internal sealed class AssetMoveBatch
    {
        readonly Func<string, string, string> validate;
        readonly Func<string, string, string> move;

        /// <param name="validate">移動できるかの検査（AssetDatabase.ValidateMoveAsset）。できるなら空文字</param>
        /// <param name="move">移動（AssetDatabase.MoveAsset）。できたら空文字</param>
        internal AssetMoveBatch(Func<string, string, string> validate, Func<string, string, string> move)
        {
            this.validate = validate;
            this.move = move;
        }

        /// <summary>全件を検査してから動かし、最後に <paramref name="commit"/> を呼ぶ。どこかで失敗したら、動かした分を戻して例外にする。</summary>
        internal void Run(IReadOnlyList<(string From, string To)> moves, Action commit)
        {
            string[] refusals = moves.Select(item => (item.From, Reason: validate(item.From, item.To)))
                .Where(item => !string.IsNullOrEmpty(item.Reason)).Select(item => item.From + ": " + item.Reason).ToArray();
            if (refusals.Length != 0)
                throw new InvalidOperationException(SpelsMessage.Format(104, "The generated assets cannot be moved, so nothing was changed. " + string.Join(" / ", refusals)));

            var completed = new Stack<(string From, string To)>();
            try
            {
                foreach ((string from, string to) in moves)
                {
                    string reason = move(from, to);
                    if (!string.IsNullOrEmpty(reason))
                        throw new InvalidOperationException(SpelsMessage.Format(104, "The generated assets cannot be moved. " + from + ": " + reason));
                    completed.Push((from, to));
                }
                commit();
            }
            catch (Exception exception)
            {
                List<string> stranded = Undo(completed);
                if (stranded.Count == 0) throw;
                // 戻せなかったものは自動では直せない。どこに残ったかを知らせ、最初の原因も失わない。
                throw new InvalidOperationException(SpelsMessage.Format(105, "The generated assets could not be moved back after a failure. Move them by hand in the Project window: "
                    + string.Join(" / ", stranded)), exception);
            }
        }

        List<string> Undo(Stack<(string From, string To)> completed)
        {
            var stranded = new List<string>();
            while (completed.Count != 0)
            {
                (string from, string to) = completed.Pop();
                string reason = move(to, from);
                if (!string.IsNullOrEmpty(reason)) stranded.Add(to + " -> " + from + " (" + reason + ")");
            }
            return stranded;
        }
    }
}
