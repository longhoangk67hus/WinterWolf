using UnityEngine;

public class StackSlot : MonoBehaviour
{
    [field: SerializeField] private StackSlot[] stackSlotNeighbors {get; set;}
    private Item currentItem;
    
    public void AddItem(Item item)
    {
        currentItem = item;
    }
    
    public void RemoveItem(Item item)
    {
        if (currentItem == item || item == null)
        {
            currentItem = null;
            
            if (item != null && item.View != null && item.View.parent == transform)
            {
                item.View.SetParent(null);
            }
        }
    }

    public bool IsEmpty()
    {
        return currentItem == null;
    }
    
    public Item GetItem()
    {
        return currentItem;
    }
    
    public StackSlot[] GetNeighbors()
    {
        return stackSlotNeighbors;
    }
}