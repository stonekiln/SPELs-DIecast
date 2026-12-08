using UnityEngine;
using UnityEngine.EventSystems;

namespace DIecast.Tests.InputSupport
{
    /// <summary>クリックを受ける UI の代わり。AddComponent で付けるので、入れ子にせず、ファイル名と型名を合わせる。</summary>
    public sealed class ClickTarget : MonoBehaviour, IPointerClickHandler
    {
        public void OnPointerClick(PointerEventData eventData) { }
    }
}
