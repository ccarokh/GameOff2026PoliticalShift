using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace PoliticalShift.Menus
{
    /// <summary>Dragging over the preview of the character editor turns it (#3666).</summary>
    public class PreviewDrag : MonoBehaviour, IDragHandler
    {
        public Action<float> Dragged;

        public void OnDrag(PointerEventData eventData)
        {
            Dragged?.Invoke(eventData.delta.x);
        }
    }
}
