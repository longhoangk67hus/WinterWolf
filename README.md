
## 1. Chuyển đổi sang Gameplay mới 

### Phân tích yêu cầu mới:
Gameplay cũ (Candy Crush):
- Swap 2 items liền kề để tạo match-3
- Auto explode khi có 3+ items cùng loại liên tiếp
- Win khi clear hết board

Gameplay mới (Push to Stack):
- Tap item trên board để đưa xuống bottom stack
- Item không thể quay lại board (except Time Attack mode)
- Match 3 items giống nhau trong stack → clear
- Win khi board trống, Lose khi stack đầy

### Implementation:

#### 1.1. Tạo ItemStack System
**File: `ItemStack.cs`**
- Quản lý 5 slots để chứa items từ board
- Mỗi slot có `StackSlot` component với collider riêng
- Logic insert: Items cùng type sẽ được insert liền nhau (grouped insertion)

```csharp
private int FindInsertPosition(Item newItem)
{
    // Tìm item cùng type cuối cùng
    // Insert item mới ngay sau item đó
    // Đảm bảo items cùng type luôn nằm liền nhau
}
```

#### 1.2. Thay đổi Input Handling
**File: `BoardController.cs - Update()`**
- **Trước:** Drag & drop để swap items
- **Sau:** Tap để select item và đưa xuống stack

```csharp
if (Input.GetMouseButtonDown(0))
{
    var hit = Physics2D.Raycast(...);
    Cell cell = hit.collider.GetComponent<Cell>();
    if (cell != null && cell.Item != null)
    {
        OnCellTapped(cell); // Đưa item xuống stack
    }
}
```

#### 1.3. Match Logic trong Stack
**File: `ItemStack.cs - ProcessGroupAndCompact()`**
- Scan qua items array để tìm 3 items liên tiếp cùng type
- Nếu tìm thấy → ExplodeView() và set null
- Sau đó compact items lại theo nhóm type

```csharp
private void ProcessGroupAndCompact()
{
    // Tìm run length = 3 của cùng type
    if (runLength == 3)
    {
        // Explode 3 items
        // Compact stack lại
    }
}
```

#### 1.4. Delayed Match Check
**File: `ItemStack.cs - DelayedMatchCheck()`**
- **Vấn đề:** User tap nhanh → nhiều items vào stack cùng lúc → race condition
- **Giải pháp:** 
  - Sử dụng `_isProcessingMatch` flag
  - Queue các items đang pending
  - Delay 0.3s trước khi check match
  - Sau khi match xong, process pending items

```csharp
private IEnumerator DelayedMatchCheck()
{
    yield return new WaitForSeconds(0.3f);
    ProcessGroupAndCompact();
    
    if (_lastMatchCount > 0)
    {
        yield return new WaitForSeconds(1f); // Animation time
    }
    
    // Process pending items
}
```

#### 1.5. Animation với DOTween
**File: `Item.cs - AnimateMoveToStack()`**
- Cache Tween để reuse, tránh memory leak
- Sequence: Scale up → Move → Scale down
- Smooth animation với Ease.OutQuad

```csharp
public void AnimateMoveToStack(Vector3 targetPosition, float duration)
{
    _moveTween?.Kill(); // Kill existing tween
    
    Sequence sequence = DOTween.Sequence();
    sequence.Append(View.DOScale(originalScale * 1.2f, 0.1f));
    sequence.Append(View.DOMove(targetPosition, duration));
    sequence.Join(View.DOScale(originalScale, duration * 0.5f));
    
    _moveTween = sequence; // Cache for reuse
}
```

#### 1.6. Win/Lose Conditions
**File: `BoardController.cs`**
- **Win:** Board.IsEmpty() → SetWin()
- **Lose:** Stack.IsFull() && !Board.IsEmpty() → SetGameOver()

```csharp
private void CheckWinCondition()
{
    if (m_board.IsEmpty())
    {
        m_gameManager.SetWin();
    }
}

private void OnStackFull()
{
    if (!m_board.IsEmpty())
    {
        m_gameManager.SetGameOver();
    }
}
```

---

## 2. Autoplay Feature

### Mục tiêu:
Tạo AI tự động chơi và **LUÔN LUÔN THẮNG** trong mọi trường hợp.

### Implementation:

#### 2.1. Scoring System cho Best Move
**File: `BoardController.cs - FindBestCellToTap()`**

Tôi thiết kế hệ thống scoring để đánh giá mỗi cell trên board:

```csharp
private Cell FindBestCellToTap()
{
    Dictionary<NormalItem.eNormalType, int> stackCount;
    // Count items by type in current stack
    
    foreach cell in board:
        float score = 100f;
        
        // Priority 1: Complete matches (HIGHEST PRIORITY)
        if (typeCount == 2)
            score += 1000f; // Tạo match ngay lập tức
        
        // Priority 2: Start new groups
        else if (typeCount == 1)
            score += 500f; // Thêm vào group đang có
        
        // Priority 3: Avoid filling stack too fast
        if (currentStackCount < maxSize * 0.7)
            score += 200f; // Ưu tiên khi stack còn trống
        
        // Random factor để tránh stuck
        score += Random.Range(-10f, 10f);
    
    return cell with highest score;
}
```

#### 2.2. Strategy Logic
**Chiến lược đảm bảo thắng:**
1. **Ưu tiên match ngay:** Nếu stack đã có 2 items cùng type → tìm item thứ 3 trên board
2. **Build groups:** Nếu có 1 item type X trong stack → tìm thêm items type X
3. **Avoid premature filling:** Không fill stack quá nhanh nếu chưa có group match
4. **Random variation:** Tránh infinite loop với cùng 1 pattern

#### 2.3. Coroutine với Delay
**File: `BoardController.cs - AutoplayCoroutine()`**

```csharp
private IEnumerator AutoplayCoroutine()
{
    while (!m_gameOver)
    {
        yield return new WaitForSeconds(m_autoplayInterval); // 0.5s
        
        if (m_gameOver || IsBusy) continue;
        
        // Wait for stack to finish processing matches
        while (_itemStack.IsBusy())
        {
            yield return new WaitForSeconds(0.1f);
        }
        
        Cell bestCell = FindBestCellToTap();
        if (bestCell != null)
        {
            OnCellTapped(bestCell);
            yield return new WaitForSeconds(1.2f); // Wait for animation
        }
    }
}
```

#### 2.4. Sync với Match Animation
**Vấn đề:** Autoplay tap quá nhanh → match chưa xong đã tap tiếp → wrong calculation

**Giải pháp:**
- Check `_itemStack.IsBusy()` trước khi tap
- Wait 1.2s sau mỗi tap (0.3s delay + 1s match animation)
- Đảm bảo stack count accurate trước khi tính toán

#### 2.5. Enable Autoplay
**File: `UIMainManager.cs`**

```csharp
public void OnClickAutoPlay()
{
    GameManager.Instance.SetupAutoPlay(
        enableAutoplay: true,
        autoplayInterval: 0.5f
    );
    ShowGame();
}
```

---

## 3. Autolose feature

### Mục tiêu:
Tạo AI chơi tệ nhất có thể để **LUÔN LUÔN THUA**.

### Implementation:

#### 3.1. Anti-Strategy - Opposite của AutoPlay
**File: `BoardController.cs - FindWorstCellToTap()`**

Scoring ngược lại hoàn toàn:

```csharp
private Cell FindWorstCellToTap()
{
    float worstScore = float.MaxValue; // Tìm score THẤP NHẤT
    
    foreach cell in board:
        float score = 100f;
        
        // AVOID creating matches (opposite of AutoPlay)
        if (typeCount == 2)
            score += 1000f; // TRÁNH complete match
        else if (typeCount == 1)
            score += 500f; // TRÁNH build group
        else if (typeCount == 0)
            score -= 100f; // ƯU TIÊN type mới (fill stack nhanh)
        
        // Prefer filling stack faster
        if (currentCount >= maxSize * 0.7)
            score -= 200f; // Fill khi stack gần đầy
        
        score += Random.Range(-50f, 50f);
    
    // Return cell with LOWEST score
    return worstCell;
}
```

#### 3.2. Strategy để Thua
1. **Avoid matches:** Không bao giờ tạo match-3
2. **Diversify types:** Tap nhiều type khác nhau vào stack
3. **Fill aggressively:** Fill stack nhanh nhất có thể
4. **Random chaos:** Random factor lớn để tạo unpredictable moves

#### 3.3. Coroutine Logic
**File: `BoardController.cs - AutoLoseCoroutine()`**

```csharp
private IEnumerator AutoLoseCoroutine()
{
    while (!m_gameOver)
    {
        yield return new WaitForSeconds(m_autoplayInterval);
        
        if (m_gameOver || IsBusy) continue;
        
        // Wait for stack processing
        while (_itemStack.IsBusy())
        {
            yield return new WaitForSeconds(0.1f);
        }
        
        Cell worstCell = FindWorstCellToTap();
        if (worstCell != null)
        {
            OnCellTapped(worstCell);
            yield return new WaitForSeconds(1.2f);
        }
    }
}
```

#### 3.4. Toggle AutoLose
**File: `UIMainManager.cs`**

```csharp
public void OnClickAutoLose()
{
    GameManager.Instance.SetupAutoLose(
        enableAutoLose: true,
        autoplayInterval: 0.5f
    );
    ShowGame();
}
```

#### 3.5. Mutual Exclusion với AutoPlay
Đảm bảo chỉ 1 mode active tại 1 thời điểm:

```csharp
public void EnableAutoLose()
{
    if (m_autoplayEnabled)
    {
        // Stop AutoPlay nếu đang chạy
        StopCoroutine(m_autoplayCoroutine);
        m_autoplayEnabled = false;
    }
    
    m_enableAutoLose = true;
    m_autoLoseCoroutine = StartCoroutine(AutoLoseCoroutine());
}
```

---

## 4. Time Attack Mode feature

### Mục tiêu:
Chế độ chơi với áp lực thời gian, cho phép undo move.

### Game Rules:
- Player có 60 giây để clear board
- Stack KHÔNG giới hạn (không lose khi stack full)
- Có thể return item từ stack về board (undo move)
- Lose nếu hết thời gian mà board chưa clear

### Implementation:

#### 4.1. Timer System
**File: `BoardController.cs - TimeAttackCoroutine()`**

```csharp
private IEnumerator TimeAttackCoroutine()
{
    m_timeAttackRemaining = 60f;
    
    while (m_timeAttackRemaining > 0 && !m_gameOver)
    {
        yield return new WaitForSeconds(1f);
        m_timeAttackRemaining -= 1f;
        
        UpdateTimeAttackUI(); // Update UI text
        
        if (m_timeAttackRemaining <= 0)
        {
            m_gameManager.SetGameOver(); // Time's up
        }
    }
}
```

#### 4.2. Disable Stack Full Lose
**File: `BoardController.cs - OnStackFull()`**

```csharp
private void OnStackFull()
{
    if (m_timeAttackMode)
    {
        // Stack full KHÔNG làm thua trong Time Attack
        Debug.Log("Stack is full but game continues!");
        return;
    }
    
    // Normal mode: lose when stack full
    if (!m_board.IsEmpty())
    {
        m_gameManager.SetGameOver();
    }
}
```

#### 4.3. Return to Board Feature
**Lưu Original Cell:**
**File: `BoardController.cs - OnCellTapped()`**

```csharp
private void OnCellTapped(Cell cell)
{
    Item item = cell.Item;
    
    // Save original position để có thể return
    item.OriginalCell = cell;
    
    cell.Free();
    _itemStack.AddItemToBottom(item);
}
```

**Tap Detection trên Stack:**
**File: `BoardController.cs - Update()`**

```csharp
if (m_timeAttackMode && _itemStack != null)
{
    // Detect tap on stack slot collider
    int slotIndex = _itemStack.GetSlotIndexFromCollider(hit.collider);
    if (slotIndex >= 0)
    {
        Item item = stackItems[slotIndex];
        _itemStack.ReturnItemToBoard(item, slotIndex);
    }
}
```

**Return Logic:**
**File: `ItemStack.cs - ReturnItemToBoard()`**

```csharp
public void ReturnItemToBoard(Item item, int slotIndex)
{
    // Remove from slot and array
    items[slotIndex] = null;
    slots[slotIndex].RemoveItem(item);
    
    // Reparent về null (remove from stack hierarchy)
    item.View.SetParent(null);
    
    // Compact stack
    CompactStack();
    
    // Trigger event để BoardController handle
    OnItemReturned?.Invoke(item, slotIndex);
}
```

**File: `BoardController.cs - OnItemReturnedToBoard()`**

```csharp
private void OnItemReturnedToBoard(Item item, int slotIndex)
{
    if (item.OriginalCell != null && item.OriginalCell.IsEmpty)
    {
        // Reparent về BoardController
        item.View.SetParent(this.transform);
        
        // Assign về cell ban đầu
        item.OriginalCell.Assign(item);
        
        // Re-enable collider
        item.View.GetComponent<Collider2D>().enabled = true;
        
        // Animate về vị trí cell
        item.View.DOMove(item.OriginalCell.transform.position, 0.3f);
    }
}
```

#### 4.4. Slot Collider System
**File: `StackSlot.cs - Awake()`**

Tự động thêm BoxCollider2D cho mỗi slot:

```csharp
private void Awake()
{
    BoxCollider2D boxCollider = GetComponent<BoxCollider2D>();
    if (boxCollider == null)
    {
        boxCollider = gameObject.AddComponent<BoxCollider2D>();
        boxCollider.size = new Vector2(1f, 1f);
    }
}
```

**File: `ItemStack.cs - GetSlotIndexFromCollider()`**

Detect tap vào slot nào:

```csharp
public int GetSlotIndexFromCollider(Collider2D col)
{
    for (int i = 0; i < slots.Length; i++)
    {
        if (slots[i].GetComponent<Collider2D>() == col)
        {
            if (!slots[i].IsEmpty() && items[i] != null)
            {
                return i; // Found slot with item
            }
        }
    }
    return -1;
}
```

#### 4.5. UI Timer Display
**File: `UIMainManager.cs - OnClickTimeAttack()`**

```csharp
public void OnClickTimeAttack()
{
    GameManager.Instance.SetupTimeAttack(
        enableTimeAttack: true,
        timerUI: timeAttackTimerText // Pass UI Text reference
    );
    ShowGame();
}
```

**File: `BoardController.cs - UpdateTimeAttackUI()`**

```csharp
private void UpdateTimeAttackUI()
{
    if (m_timeAttackTimerUI != null)
    {
        int minutes = Mathf.FloorToInt(m_timeAttackRemaining / 60);
        int seconds = Mathf.FloorToInt(m_timeAttackRemaining % 60);
        m_timeAttackTimerUI.text = $"{minutes:00}:{seconds:00}";
    }
}
```

---



