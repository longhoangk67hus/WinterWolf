using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ItemStack : MonoBehaviour
{
    public delegate void OnItemReturnedToBoard(Item item, int slotIndex);
    public event OnItemReturnedToBoard OnItemReturned;
    
    [field: SerializeField] private int stackSize { get; set; }
    private Item[] items;
    [field: SerializeField] private float matchCheckDelay = 0.3f;

    public event Action OnStackFull;
    public event Action OnStackChanged;
    
    private Coroutine _matchCheckCoroutine;
    private bool _isProcessingMatch;
    private Queue<Item> _pendingItems = new Queue<Item>();
    private int _lastMatchCount;
    
    [field: SerializeField] private StackSlot[] slots;

    private void Awake()
    {
        items = new Item[stackSize];
        
        if (slots == null || slots.Length != stackSize)
        {
            Debug.LogWarning($"ItemStack: Expected {stackSize} slots, found {slots?.Length ?? 0}. Please assign slots in Inspector!");
        }
    }

    public void AddItemToBottom(Item item)
    {
        if (item == null) return;
        
        if (_isProcessingMatch)
        {
            _pendingItems.Enqueue(item);
            return;
        }
        
        if (items.Length != stackSize)
        {
            items = new Item[stackSize];
        }
        
        int insertIndex = FindInsertPosition(item);
        
        if (insertIndex == -1)
        {
            OnStackFull?.Invoke();
            return;
        }
        
        InsertItemAt(item, insertIndex);
        
        item.SetCell(null);
        if (item.View != null)
        {
            var col2d = item.View.GetComponent<Collider2D>();
            if (col2d)
            {
                col2d.enabled = false;
            }
            item.SetViewRoot(transform);
        }
        
        AnimateItemsToPositions();
        
        OnStackChanged?.Invoke();
        
        if (_matchCheckCoroutine != null)
        {
            StopCoroutine(_matchCheckCoroutine);
        }
        
        _isProcessingMatch = true;
        _matchCheckCoroutine = StartCoroutine(DelayedMatchCheck());
    }
    
    public void ReturnItemToBoard(Item item, int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= stackSize) return;
        if (items[slotIndex] == null) return;

        Item itemToReturn = items[slotIndex];
        
        if (slots != null && slotIndex < slots.Length)
        {
            slots[slotIndex].RemoveItem(itemToReturn);
        }
        
        items[slotIndex] = null;
        
        if (itemToReturn.View != null)
        {
            itemToReturn.View.SetParent(null);
        }

        CompactStack();
        OnItemReturned?.Invoke(itemToReturn, slotIndex);
    }

    private void CompactStack()
    {
        if (slots == null) return;
        
        bool anyMoved = true;
        int maxPasses = stackSize;
        int passCount = 0;
        
        while (anyMoved && passCount < maxPasses)
        {
            anyMoved = false;
            passCount++;
            
            for (int i = 1; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                
                int targetSlot = FindLeftmostValidSlot(i);
                
                if (targetSlot != -1 && targetSlot < i)
                {
                    items[targetSlot] = items[i];
                    items[i] = null;
                    
                    if (slots != null && targetSlot < slots.Length)
                    {
                        slots[targetSlot].AddItem(items[targetSlot]);
                    }
                    if (slots != null && i < slots.Length)
                    {
                        slots[i].RemoveItem(null);
                    }
                    
                    anyMoved = true;
                }
            }
        }
        
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] != null)
            {
                Vector3 targetPosition = GetSlotPosition(i);
                items[i].AnimateMoveToStack(targetPosition, 0.3f);
            }
        }
    }
    
    private Vector3 GetSlotPosition(int index)
    {
        if (slots != null && index >= 0 && index < slots.Length)
        {
            return slots[index].transform.position;
        }
        return transform.position;
    }

    private IEnumerator DelayedMatchCheck()
    {
        yield return new WaitForSeconds(matchCheckDelay);
        
        ProcessGroupAndCompact();
        if (_lastMatchCount > 0)
        {
            yield return new WaitForSeconds(1f);
        }
        _isProcessingMatch = false;
        
        if (_pendingItems.Count > 0)
        {
            List<Item> itemsToProcess = new List<Item>(_pendingItems);
            _pendingItems.Clear();
            
            // Add pending items one by one, stop if stack becomes full
            int addedCount = 0;
            foreach (var pendingItem in itemsToProcess)
            {
                if (IsFull())
                {
                    Debug.LogWarning($"Stack became full after adding {addedCount} items. {itemsToProcess.Count - addedCount} items remain in queue.");
                    for (int i = addedCount; i < itemsToProcess.Count; i++)
                    {
                        _pendingItems.Enqueue(itemsToProcess[i]);
                    }
                    AddItemToBottom(pendingItem);
                    yield break;
                }
                
                AddItemToBottomImmediate(pendingItem);
                addedCount++;
            }

            if (addedCount > 0)
            {
                _isProcessingMatch = true;
                _matchCheckCoroutine = StartCoroutine(DelayedMatchCheck());
                yield break;
            }
        }
        
        if (IsFull())
        {
            OnStackFull?.Invoke();
        }
        
        _matchCheckCoroutine = null;
    }
    
    private void AddItemToBottomImmediate(Item item)
    {
        if (item == null) return;
        
        if (items.Length != stackSize)
        {
            items = new Item[stackSize];
        }
        
        if (IsFull())
        {
            Debug.LogWarning("AddItemToBottomImmediate: Stack is full, cannot add item");
            return;
        }
        
        int insertIndex = FindInsertPosition(item);
        
        if (insertIndex == -1)
        {
            Debug.LogWarning("AddItemToBottomImmediate: No insert position found");
            return;
        }
        
        InsertItemAt(item, insertIndex);
        
        item.SetCell(null);
        if (item.View != null)
        {
            var col2d = item.View.GetComponent<Collider2D>();
            if (col2d)
            {
                col2d.enabled = false;
            }
            item.SetViewRoot(this.transform);
        }
        
        AnimateItemsToPositions();
        OnStackChanged?.Invoke();
    }
    
    private int FindInsertPosition(Item newItem)
    {
        var newNormal = newItem as NormalItem;
        
        if (newNormal == null)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) return i;
            }
            return -1;
        }
        
        int lastSameTypeIndex = -1;
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] == null) break;

            if (items[i] is NormalItem normalItem && normalItem.ItemType == newNormal.ItemType)
            {
                lastSameTypeIndex = i;
            }
        }
        
        // If found same type, insert right after it
        if (lastSameTypeIndex != -1)
        {
            return lastSameTypeIndex + 1;
        }
        
        // Otherwise, add to the end
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] == null) return i;
        }
        
        return -1;
    }
    
    private void InsertItemAt(Item item, int index)
    {
        if (index < 0 || index >= items.Length)
        {
            return;
        }
        
        if (items[index] == null)
        {
            items[index] = item;
            
            if (slots != null && index < slots.Length)
            {
                slots[index].AddItem(item);
            }
            return;
        }
        
        if (items[items.Length - 1] != null)
        {
            Debug.LogWarning("InsertItemAt: Cannot shift items, stack is full!");
            return;
        }
        
        for (int i = items.Length - 1; i > index; i--)
        {
            items[i] = items[i - 1];
            
            if (slots != null && i < slots.Length)
            {
                if (items[i] != null)
                {
                    slots[i].AddItem(items[i]);
                }
                else
                {
                    slots[i].RemoveItem(null);
                }
            }
        }
        
        items[index] = item;
        
        if (slots != null && index < slots.Length)
        {
            slots[index].AddItem(item);
        }
    }
    
    private void AnimateItemsToPositions()
    {
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] != null)
            {
                items[i].SetViewRoot(this.transform);
                Vector3 targetPosition = GetSlotPosition(i);
                items[i].AnimateMoveToStack(targetPosition, 0.3f);
            }
        }
    }

    private bool IsFull()
    {
        foreach (var item in items)
        {
            if (item == null) return false;
        }

        return true;
    }

    private void ProcessGroupAndCompact()
    {
        _lastMatchCount = 0;
        bool anyCleared = false;
        int i = 0;
        while (i < items.Length)
        {
            if (items[i] == null)
            {
                i++;
                continue;
            }
            
            var baseNormal = items[i] as NormalItem;
            if (baseNormal == null)
            {
                i++;
                continue;
            }

            int j = i + 1;
            while (j < items.Length && items[j] != null)
            {
                if (items[j] is NormalItem nextNormal && nextNormal.ItemType == baseNormal.ItemType)
                {
                    j++;
                }
                else
                {
                    break;
                }
            }
            int runLength = j - i;
            if (runLength == 3)
            {
                _lastMatchCount += 3;
                for (int k = i; k < j; k++)
                {
                    if (items[k] != null)
                    {
                        if (slots != null && k < slots.Length)
                        {
                            slots[k].RemoveItem(items[k]);
                        }
                        
                        items[k].ExplodeView();
                        items[k] = null;
                    }
                }
                anyCleared = true;
                i = j;
            }
            else
            {
                i = j;
            }
        }

        if (anyCleared)
        {
            CompactLeftAndRepositionView();
            OnStackChanged?.Invoke();
        }
    }

    private void CompactLeftAndRepositionView()
    {
        if (slots == null) return;
        
        List<Item> allItems = new List<Item>();
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] != null)
            {
                allItems.Add(items[i]);
            }
        }
        
        Dictionary<NormalItem.eNormalType, List<Item>> itemsByType = new Dictionary<NormalItem.eNormalType, List<Item>>();
        List<Item> otherItems = new List<Item>(); 
        
        foreach (var item in allItems)
        {
            if (item is NormalItem normalItem)
            {
                if (!itemsByType.ContainsKey(normalItem.ItemType))
                {
                    itemsByType[normalItem.ItemType] = new List<Item>();
                }
                itemsByType[normalItem.ItemType].Add(item);
            }
            else
            {
                otherItems.Add(item);
            }
        }
        
        for (int i = 0; i < items.Length; i++)
        {
            items[i] = null;
            if (slots != null && i < slots.Length)
            {
                slots[i].RemoveItem(null);
            }
        }
        
        int currentSlot = 0;
        
        foreach (var typeGroup in itemsByType.Values)
        {
            foreach (var item in typeGroup)
            {
                if (currentSlot >= items.Length) break;
                
                items[currentSlot] = item;
                if (slots != null && currentSlot < slots.Length)
                {
                    slots[currentSlot].AddItem(item);
                }
                currentSlot++;
            }
        }
        
        foreach (var item in otherItems)
        {
            if (currentSlot >= items.Length) break;
            
            items[currentSlot] = item;
            if (slots != null && currentSlot < slots.Length)
            {
                slots[currentSlot].AddItem(item);
            }
            currentSlot++;
        }
        
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] != null)
            {
                items[i].SetViewRoot(transform);
                Vector3 targetPosition = GetSlotPosition(i);
                items[i].AnimateMoveToStack(targetPosition, 0.25f);
            }
        }
    }
    
    /// <summary>
    /// Find the leftmost slot where this item can move to.
    /// An item can only move to an empty slot if that slot has no neighbors with items,
    /// OR if the neighbors have the same type as this item.
    /// </summary>
    private int FindLeftmostValidSlot(int currentIndex)
    {
        if (currentIndex < 0 || currentIndex >= items.Length) return -1;
        if (items[currentIndex] == null) return -1;
        
        Item itemToMove = items[currentIndex];
        NormalItem normalToMove = itemToMove as NormalItem;
        
        // Try to find leftmost valid slot
        for (int targetIndex = 0; targetIndex < currentIndex; targetIndex++)
        {
            // Slot must be empty
            if (items[targetIndex] != null) continue;
            
            // Check if this slot is valid (no conflicting neighbors)
            if (IsSlotValidForItem(targetIndex, normalToMove))
            {
                return targetIndex;
            }
        }
        
        return -1;
    }
    
    /// <summary>
    /// Check if a slot is valid for an item.
    /// A slot is valid if it's empty AND won't create a conflict with existing neighbors.
    /// We only care about neighbors that ALREADY HAVE items - empty slots don't block placement.
    /// </summary>
    private bool IsSlotValidForItem(int slotIndex, NormalItem itemToPlace)
    {
        if (slotIndex < 0 || slotIndex >= slots.Length) return false;
        if (slots[slotIndex] == null) return false;
        
        // Get neighbors from the slot
        StackSlot slot = slots[slotIndex];
        StackSlot[] neighbors = slot.GetNeighbors();
        
        if (neighbors == null || neighbors.Length == 0)
        {
            // No neighbors defined, allow placement
            return true;
        }
        
        // Only check neighbors that have items
        foreach (var neighbor in neighbors)
        {
            if (neighbor == null) continue;
            
            // Find the neighbor's index
            int neighborIndex = System.Array.IndexOf(slots, neighbor);
            if (neighborIndex == -1 || neighborIndex >= items.Length) continue;
            
            Item neighborItem = items[neighborIndex];

            if (neighborItem != null)
            {
                NormalItem neighborNormal = neighborItem as NormalItem;

                if (itemToPlace != null && neighborNormal != null)
                {
                    if (neighborNormal.ItemType != itemToPlace.ItemType)
                    {
                        return false;
                    }
                }
            }
        }
        return true;
    }

    public int CurrentCount()
    {
        int c = 0;
        foreach (var item in items)
        {
            if (item != null) c++;
        }
        return c;
    }

    public Item[] GetItems()
    {
        return items;
    }

    public void ClearAll()
    {
        if (_matchCheckCoroutine != null)
        {
            StopCoroutine(_matchCheckCoroutine);
            _matchCheckCoroutine = null;
        }
        
        _isProcessingMatch = false;
        
        _pendingItems.Clear();
        
        if (items == null) return;
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] != null)
            {
                // Remove from slot
                if (slots != null && i < slots.Length)
                {
                    slots[i].RemoveItem(items[i]);
                }
                
                items[i].ExplodeView();
                items[i] = null;
            }
        }
        OnStackChanged?.Invoke();
    }

    public bool IsBusy()
    {
        return _isProcessingMatch || _matchCheckCoroutine != null;
    }

    public int GetSlotIndexForItem(Item item)
    {
        if (item == null) return -1;
        
        for (int i = 0; i < items.Length; i++)
        {
            if (items[i] == item)
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// Get item at a world position (for click detection)
    /// Returns the slot index if clicked on an item, -1 otherwise
    /// </summary>
    public int GetSlotIndexAtPosition(Vector3 worldPosition)
    {
        if (slots == null) return -1;
        
        float closestDistance = float.MaxValue;
        int closestIndex = -1;
        
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null && !slots[i].IsEmpty())
            {
                Vector3 slotPos = slots[i].transform.position;
                float distance = Vector3.Distance(worldPosition, slotPos);
                
                if (distance < closestDistance)
                {
                    closestDistance = distance;
                    closestIndex = i;
                }
            }
        }
        
        // Return index only if click is reasonably close (within 1 unit)
        if (closestDistance < 1f && closestIndex >= 0 && closestIndex < items.Length && items[closestIndex] != null)
        {
            return closestIndex;
        }
        
        return -1;
    }
    
    /// <summary>
    /// Get slot index from a collider (when clicking on slot colliders)
    /// </summary>
    public int GetSlotIndexFromCollider(Collider2D col)
    {
        if (col == null || slots == null) return -1;
        
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] != null)
            {
                Collider2D slotCollider = slots[i].GetComponent<Collider2D>();
                
                if (slotCollider == col)
                {
                    if (!slots[i].IsEmpty() && i < items.Length && items[i] != null)
                    {
                        return i;
                    }
                    break;
                }
            }
        }
        
        return -1;
    }
}