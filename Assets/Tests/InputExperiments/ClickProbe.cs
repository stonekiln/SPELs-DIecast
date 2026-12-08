using UnityEngine;
using UnityEngine.EventSystems;

namespace DIecast.Tests.InputExperiments
{
    /// <summary>UI のクリックを数える受け手。ObservableEventTrigger と同じ EventSystem の受け口（IPointerClickHandler）を使う。</summary>
    sealed class ClickProbe : MonoBehaviour, IPointerClickHandler
    {
        public int Clicks;
        public void OnPointerClick(PointerEventData eventData) => Clicks++;
    }
}
