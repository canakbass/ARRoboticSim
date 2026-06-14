using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class TaskDragHandler : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public Transform container;
    public Transform targetRow;
    public System.Action<int, int> onReorder; // oldIndex, newIndex

    private GameObject placeholder;
    private int originalIndex;

    public void OnBeginDrag(PointerEventData eventData)
    {
        originalIndex = targetRow.GetSiblingIndex();

        // Create placeholder
        placeholder = new GameObject("Placeholder");
        LayoutElement le = placeholder.AddComponent<LayoutElement>();
        le.preferredHeight = targetRow.GetComponent<RectTransform>().rect.height;
        placeholder.transform.SetParent(container, false);
        placeholder.transform.SetSiblingIndex(originalIndex);

        // Disconnect item from layout temporarily to move it freely
        targetRow.SetParent(container.parent, true);
    }

    public void OnDrag(PointerEventData eventData)
    {
        // X ve Y ekseninde serbest takip
        targetRow.position = eventData.position;

        // Bulunduğumuz mesafeye göre en yakın elemanı bul (Grid için uygun yöntem)
        int newIndex = originalIndex;
        float minDistance = float.MaxValue;
        
        for (int i = 0; i < container.childCount; i++)
        {
            Transform child = container.GetChild(i);
            if (child != placeholder && child != targetRow)
            {
                float dist = Vector2.Distance(eventData.position, child.position);
                if (dist < minDistance)
                {
                    minDistance = dist;
                    newIndex = i;
                }
            }
        }

        if (placeholder.transform.GetSiblingIndex() != newIndex)
        {
            placeholder.transform.SetSiblingIndex(newIndex);
        }
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        int newIndex = placeholder.transform.GetSiblingIndex();
        targetRow.SetParent(container, false);
        targetRow.SetSiblingIndex(newIndex);
        Destroy(placeholder);

        if (originalIndex != newIndex && onReorder != null)
        {
            onReorder(originalIndex, newIndex);
        }
    }
}
