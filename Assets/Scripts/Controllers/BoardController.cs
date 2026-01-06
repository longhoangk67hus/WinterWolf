using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
public class BoardController : MonoBehaviour
{
    public event Action OnMoveEvent = delegate { };

    public bool IsBusy { get; private set; }

    private ItemStack _itemStack;

    private Board m_board;

    private GameManager m_gameManager;

    // private bool m_isDragging;

    private Camera m_cam;

    // private Collider2D m_hitCollider;

    private GameSettings m_gameSettings;

    private List<Cell> m_potentialMatch;

    private float m_timeAfterFill;

    private bool m_hintIsShown;

    private bool m_gameOver;

    private bool m_autoplayEnabled = false;
    private float m_autoplayInterval = 0.5f;
    private Coroutine m_autoplayCoroutine;

    private bool m_enableAutoLose = false;
    private Coroutine m_autoLoseCoroutine;
    
    [field: SerializeField] private bool m_timeAttackMode = false;
    private readonly float m_timeAttackDuration = 60f;
    private float m_timeAttackRemaining = 0f;
    private Coroutine m_timeAttackCoroutine = null;
    private Text m_timeAttackTimerUI = null;
    
    
    
    public void EnableAutoplay(float interval = 0.5f)
    {
        m_autoplayEnabled = true;
        m_autoplayInterval = interval;
        
        // If board already filled, start autoplay now
        if (m_autoplayCoroutine == null && m_board != null)
        {
            m_autoplayCoroutine = StartCoroutine(AutoplayCoroutine());
        }
    }

    public void EnableAutoLose()
    {
        m_enableAutoLose = !m_enableAutoLose;
        if (m_enableAutoLose)
        {
            if (m_autoplayEnabled)
            {
                m_autoplayEnabled = false;
                if (m_autoplayCoroutine != null)
                {
                    StopCoroutine(m_autoplayCoroutine);
                    m_autoplayCoroutine = null;
                }
            }

            if (m_autoLoseCoroutine == null)
            {
                m_autoLoseCoroutine = StartCoroutine(AutoLoseCoroutine());
            }
        }
        else
        {
            if (m_autoLoseCoroutine != null)
            {
                StopCoroutine(m_autoLoseCoroutine);
                m_autoLoseCoroutine = null;
            }
        }
    }

    private IEnumerator AutoLoseCoroutine()
    {
        Debug.Log("AutoLoseCoroutine started");
        while (!m_gameOver)
        {
            yield return new WaitForSeconds(m_autoplayInterval);
            if (m_gameOver || IsBusy) continue;
            if (_itemStack != null)
            {
                while (_itemStack.IsBusy())
                {
                    yield return new WaitForSeconds(0.1f);
                }
            }

            Cell worstCell = FindWorstCellToTap();
            if (worstCell != null && worstCell.Item != null)
            {
                OnCellTapped(worstCell, worstCell.Item);
                yield return new WaitForSeconds(1.2f);
            }
            else
            {
                Debug.Log("No more cells - autolose failed to lose");
                break;
            }
        }

        m_autoLoseCoroutine = null;
    }

    private Cell FindWorstCellToTap()
    {
        if(_itemStack == null) return null;

        Dictionary<NormalItem.eNormalType, int> stackCount = new Dictionary<NormalItem.eNormalType, int>();

        Cell worstCell = null;
        float worstScore = float.MaxValue;

        for (int x = 0; x < m_gameSettings.BoardSizeX; x++)
        {
            for (int y = 0; y < m_gameSettings.BoardSizeY; y++)
            {
                Cell cell = m_board.GetCell(x, y);
                if (cell == null || cell.Item == null) continue;

                NormalItem normalItem = cell.Item as NormalItem;
                if (normalItem == null) continue;

                float score = 100f;

                // AVOID creating matches
                int typeCount = stackCount.ContainsKey(normalItem.ItemType) ? stackCount[normalItem.ItemType] : 0;
            
                if (typeCount == 2)
                {
                    score += 1000f; // Avoid completing match of 3
                }
                else if (typeCount == 1)
                {
                    score += 500f; // Avoid getting closer to match
                }
                else if (typeCount == 0)
                {
                    score -= 100f; // Prefer adding new unmatched types
                }

                // Prefer filling stack faster
                int currentCount = _itemStack.CurrentCount();
                if (currentCount >= m_gameSettings.BoardSizeX * 0.7f)
                {
                    score -= 200f; // Stack almost full, add more
                }

                // Random factor
                score += UnityEngine.Random.Range(-50f, 50f);

                if (score < worstScore)
                {
                    worstScore = score;
                    worstCell = cell;
                }
            }
        }

        return worstCell;
    }

    public void StartGame(GameManager gameManager,
        GameSettings gameSettings,
        bool enableAutoplay = false,
        float autoplayInterval = 0.5f,
        bool enableAutoLose = true,
        bool enableTimeAttack = false,
        Text timeAttackUI = null)
    {
        m_gameManager = gameManager;

        m_gameSettings = gameSettings;

        m_gameManager.StateChangedAction += OnGameStateChange;

        // Set autoplay before filling board
        if (enableAutoplay)
        {
            m_autoplayEnabled = true;
            m_autoplayInterval = autoplayInterval;
        }

        if (enableAutoLose)
        {
            m_enableAutoLose = true;
            m_autoplayInterval = autoplayInterval;
        }

        if (enableTimeAttack)
        {
            m_timeAttackMode = true;
            m_timeAttackRemaining = m_timeAttackDuration;
            m_timeAttackTimerUI = timeAttackUI;
            
            if (m_timeAttackTimerUI != null)
            {
                UpdateTimeAttackUI();
            }
        }
        m_cam = Camera.main;

        GameObject itemStackPrefab = Resources.Load<GameObject>(Constants.PREFAB_ITEM_STACK);
        if (itemStackPrefab != null)
        {
            GameObject itemStackObj = Instantiate(itemStackPrefab, this.transform);
            itemStackObj.name = "ItemStack";
            _itemStack = itemStackObj.GetComponent<ItemStack>();
            
            if (_itemStack != null)
            {
                _itemStack.OnStackFull += OnStackFull;
                _itemStack.OnItemReturned += OnItemReturnedToBoard;

                // Enable return to board feature for Time Attack mode
                // if (enableTimeAttack)
                // {
                //     _itemStack.SetReturnToBoardEnabled(true);
                // }
            }
        }
        else
        {
            Debug.LogError("ItemStack prefab not found at path: " + Constants.PREFAB_ITEM_STACK);
        }

        m_board = new Board(transform, gameSettings);

        Fill();
    }

    private void Fill()
    {
        m_board.Fill();
        IsBusy = false;

        // Start autoplay if enabled
        if (m_autoplayEnabled && m_autoplayCoroutine == null)
        {
            Debug.Log("Starting autoplay coroutine...");
            m_autoplayCoroutine = StartCoroutine(AutoplayCoroutine());
        }
        else if (m_enableAutoLose && m_autoLoseCoroutine == null)
        {
            Debug.Log("Starting autolose coroutine");
            m_autoLoseCoroutine = StartCoroutine(AutoLoseCoroutine());
        }
        else if (m_timeAttackMode && m_timeAttackCoroutine == null)
        {
            Debug.Log("Starting time attack coroutine");
            m_timeAttackCoroutine = StartCoroutine(TimeAttackCoroutine());
        }
    }

    private void OnGameStateChange(GameManager.eStateGame state)
    {
        switch (state)
        {
            case GameManager.eStateGame.GAME_STARTED:
                IsBusy = false;
                break;
            case GameManager.eStateGame.PAUSE:
                IsBusy = true;
                break;
            case GameManager.eStateGame.GAME_WIN:
                break;
            case GameManager.eStateGame.GAME_LOSE:
                m_gameOver = true;
                StopHints();
                break;
        }
    }


    public void Update()
    {
        if (m_gameOver) return;
        if ((IsBusy) || (_itemStack != null && _itemStack.IsBusy())) return;
        
        // if (!m_hintIsShown)
        // {
        //     m_timeAfterFill += Time.deltaTime;
        //     if (m_timeAfterFill > m_gameSettings.TimeForHint)
        //     {
        //         m_timeAfterFill = 0f;
        //         ShowHint();
        //     }
        // }

        if (Input.GetMouseButtonDown(0))
        {
            var hit = Physics2D.Raycast(m_cam.ScreenToWorldPoint(Input.mousePosition), Vector2.zero);
            if (hit.collider != null)
            {
                Cell cell = hit.collider.GetComponent<Cell>();
                if (cell != null)
                {
                    Item item = cell.Item; // Store reference to prevent race condition
                    if (item != null)
                    {
                        OnCellTapped(cell, item);
                    }
                }
                else if (m_timeAttackMode && _itemStack != null)
                {
                    int slotIndex = _itemStack.GetSlotIndexFromCollider(hit.collider);
                    if (slotIndex >= 0)
                    {
                        Item[] stackItems = _itemStack.GetItems();
                        if (stackItems != null && slotIndex < stackItems.Length && stackItems[slotIndex] != null)
                        {
                            Debug.Log($"Tapped on stack slot {slotIndex}, returning item to board");
                            _itemStack.ReturnItemToBoard(stackItems[slotIndex], slotIndex);
                        }
                    }
                }
            }
        }

        // if (Input.GetMouseButtonUp(0))
        // {
        //     ResetRayCast();
        // }
        //
        // if (Input.GetMouseButton(0) && m_isDragging)
        // {
        //     var hit = Physics2D.Raycast(m_cam.ScreenToWorldPoint(Input.mousePosition), Vector2.zero);
        //     if (hit.collider != null)
        //     {
        //         if (m_hitCollider != null && m_hitCollider != hit.collider)
        //         {
        //             StopHints();
        //
        //             Cell c1 = m_hitCollider.GetComponent<Cell>();
        //             Cell c2 = hit.collider.GetComponent<Cell>();
        //             if (AreItemsNeighbor(c1, c2))
        //             {
        //                 IsBusy = true;
        //                 SetSortingLayer(c1, c2);
        //                 m_board.Swap(c1, c2, () =>
        //                 {
        //                     FindMatchesAndCollapse(c1, c2);
        //                 });
        //
        //                 ResetRayCast();
        //             }
        //         }
        //     }
        //     else
        //     {
        //         ResetRayCast();
        //     }
        // }
        
    }

    private void OnCellTapped(Cell cell, Item item)
    {
        if (cell == null || item == null)
        {
            Debug.LogWarning("OnCellTapped: cell or item is null");
            return;
        }

        if (_itemStack == null)
        {
            Debug.LogError("OnCellTapped: _itemStack is null");
            return;
        }
        
        item.OriginalCell = cell;
        
        cell.Free();
        _itemStack.AddItemToBottom(item);
        CheckWinCondition();
    }

    private void CheckWinCondition()
    {
        if (m_board != null && m_board.IsEmpty())
        {
            m_gameManager.SetWin();
        }
    }

    private void OnStackFull()
    {
        if (m_timeAttackMode)
        {
            Debug.Log("Stack is full in Time Attack Mode - but game continues!");
            return;
        }
        
        if (!m_board.IsEmpty())
        {
            m_gameManager.SetGameOver();
        }
    }

    private void OnItemReturnedToBoard(Item item, int slotIndex)
    {
        if (item == null) return;
        
        if (m_timeAttackMode && item.OriginalCell != null && item.OriginalCell.IsEmpty)
        {
            if (item.View != null)
            {
                item.View.SetParent(transform);
            }
            item.OriginalCell.Assign(item);
            
            if (item.View != null)
            {
                var col2d = item.View.GetComponent<Collider2D>();
                if (col2d) col2d.enabled = true;
            }
            
            if (item.View != null)
            {
                item.View.DOMove(item.OriginalCell.transform.position, 0.3f).SetEase(Ease.OutQuad);
            }
        }
    }

    // private void ResetRayCast()
    // {
    //     m_isDragging = false;
    //     m_hitCollider = null;
    // }

    private void FindMatchesAndCollapse(Cell cell1, Cell cell2)
    {
        if (cell1.Item is BonusItem)
        {
            cell1.ExplodeItem();
            StartCoroutine(ShiftDownItemsCoroutine());
        }
        else if (cell2.Item is BonusItem)
        {
            cell2.ExplodeItem();
            StartCoroutine(ShiftDownItemsCoroutine());
        }
        else
        {
            List<Cell> cells1 = GetMatches(cell1);
            List<Cell> cells2 = GetMatches(cell2);

            List<Cell> matches = new List<Cell>();
            matches.AddRange(cells1);
            matches.AddRange(cells2);
            matches = matches.Distinct().ToList();

            if (matches.Count < m_gameSettings.MatchesMin)
            {
                m_board.Swap(cell1, cell2, () =>
                {
                    IsBusy = false;
                });
            }
            else
            {
                OnMoveEvent();

                CollapseMatches(matches, cell2);
            }
        }
    }

    private void FindMatchesAndCollapse()
    {
        List<Cell> matches = m_board.FindFirstMatch();

        if (matches.Count > 0)
        {
            CollapseMatches(matches, null);
        }
        else
        {
            m_potentialMatch = m_board.GetPotentialMatches();
            if (m_potentialMatch.Count > 0)
            {
                IsBusy = false;

                m_timeAfterFill = 0f;
            }
            else
            {
                StartCoroutine(ShuffleBoardCoroutine());
            }
        }
    }

    private List<Cell> GetMatches(Cell cell)
    {
        List<Cell> listHor = m_board.GetHorizontalMatches(cell);
        if (listHor.Count < m_gameSettings.MatchesMin)
        {
            listHor.Clear();
        }

        List<Cell> listVert = m_board.GetVerticalMatches(cell);
        if (listVert.Count < m_gameSettings.MatchesMin)
        {
            listVert.Clear();
        }

        return listHor.Concat(listVert).Distinct().ToList();
    }

    private void CollapseMatches(List<Cell> matches, Cell cellEnd)
    {
        for (int i = 0; i < matches.Count; i++)
        {
            matches[i].ExplodeItem();
        }

        if(matches.Count > m_gameSettings.MatchesMin)
        {
            m_board.ConvertNormalToBonus(matches, cellEnd);
        }

        StartCoroutine(ShiftDownItemsCoroutine());
    }

    private IEnumerator ShiftDownItemsCoroutine()
    {
        m_board.ShiftDownItems();

        yield return new WaitForSeconds(0.2f);

        m_board.FillGapsWithNewItems();

        yield return new WaitForSeconds(0.2f);

        FindMatchesAndCollapse();
    }

    private IEnumerator RefillBoardCoroutine()
    {
        m_board.ExplodeAllItems();

        yield return new WaitForSeconds(0.2f);

        m_board.Fill();

        yield return new WaitForSeconds(0.2f);

        FindMatchesAndCollapse();
    }

    private IEnumerator ShuffleBoardCoroutine()
    {
        m_board.Shuffle();

        yield return new WaitForSeconds(0.3f);

        FindMatchesAndCollapse();
    }

    private void UpdateTimeAttackUI()
    {
        if (m_timeAttackTimerUI != null)
        {
            int seconds = Mathf.CeilToInt(m_timeAttackRemaining);
            m_timeAttackTimerUI.text = string.Format("TIME ATTACK:\n{0:00}s", seconds);
        }
    }

    private IEnumerator TimeAttackCoroutine()
    {
        Debug.Log($"Time Attack started! {m_timeAttackDuration} seconds to clear the board.");

        while (m_timeAttackRemaining > 0f && !m_gameOver)
        {
            yield return new WaitForSeconds(0.1f);
            m_timeAttackRemaining -= 0.1f;
            
            UpdateTimeAttackUI();
        }

        if (!m_gameOver && m_timeAttackRemaining <= 0f)
        {
            Debug.Log("Time Attack failed! Time ran out");
            m_gameManager.SetGameOver();
        }
        
        m_timeAttackCoroutine = null;
    }

    private void SetSortingLayer(Cell cell1, Cell cell2)
    {
        if (cell1.Item != null) cell1.Item.SetSortingLayerHigher();
        if (cell2.Item != null) cell2.Item.SetSortingLayerLower();
    }

    private bool AreItemsNeighbor(Cell cell1, Cell cell2)
    {
        return cell1.IsNeighbour(cell2);
    }

    internal void Clear()
    {
        if (_itemStack != null)
        {
            _itemStack.OnStackFull -= OnStackFull;
            _itemStack.OnItemReturned -= OnItemReturnedToBoard;
            GameObject.Destroy(_itemStack.gameObject);
            _itemStack = null;
        }

        m_board.Clear();
    }

    private void ShowHint()
    {
        // m_hintIsShown = true;
        // foreach (var cell in m_potentialMatch)
        // {
        //     cell.AnimateItemForHint();
        // }
    }

    private void StopHints()
    {
        // m_hintIsShown = false;
        // foreach (var cell in m_potentialMatch)
        // {
        //     cell.StopHintAnimation();
        // }
        // m_potentialMatch.Clear();
    }

    private IEnumerator AutoplayCoroutine()
    {
        Debug.Log("AutoplayCoroutine started!");
        
        while (!m_gameOver)
        {
            yield return new WaitForSeconds(m_autoplayInterval);

            if (m_gameOver || IsBusy) 
            {
                continue;
            }

            if (_itemStack.IsBusy())
            {
                while (_itemStack.IsBusy())
                {
                    yield return new WaitForSeconds(0.1f);
                }
            }

            Cell bestCell = FindBestCellToTap();
            if (bestCell != null && bestCell.Item != null)
            {
                OnCellTapped(bestCell, bestCell.Item);
                yield return new WaitForSeconds(1.2f);
            }
            else
            {
                break;
            }
        }

        m_autoplayCoroutine = null;
    }

    private Cell FindBestCellToTap()
    {
        Cell matchCell = FindCellThatCreatesMatch();
        if (matchCell != null)
        {
            return matchCell;
        }

        if (_itemStack != null && _itemStack.CurrentCount() > m_gameSettings.BoardSizeX * 0.7f)
        {
            Cell stackTypeCell = FindCellMatchingStackItems();
            if (stackTypeCell != null)
            {
                return stackTypeCell;
            }
        }

        Cell mostCommonCell = FindMostCommonItemCell();
        if (mostCommonCell != null)
        {
            return mostCommonCell;
        }
        return FindRandomNonEmptyCell();
    }

    private Cell FindCellThatCreatesMatch()
    {
        if (_itemStack == null) return null;

        Dictionary<NormalItem.eNormalType, int> stackCounts = GetStackItemCounts();

        foreach (var kvp in stackCounts)
        {
            if (kvp.Value == 2)
            {
                // Find this type on board
                Cell cell = FindCellWithItemType(kvp.Key);
                if (cell != null) return cell;
            }
        }

        return null;
    }

    private Cell FindCellMatchingStackItems()
    {
        if (_itemStack == null) return null;

        Dictionary<NormalItem.eNormalType, int> stackCounts = GetStackItemCounts();

        foreach (var kvp in stackCounts)
        {
            Cell cell = FindCellWithItemType(kvp.Key);
            if (cell != null) return cell;
        }

        return null;
    }

    private Cell FindMostCommonItemCell()
    {
        Dictionary<NormalItem.eNormalType, int> boardCounts = new Dictionary<NormalItem.eNormalType, int>();
        Dictionary<NormalItem.eNormalType, Cell> firstCellOfType = new Dictionary<NormalItem.eNormalType, Cell>();

        for (int x = 0; x < m_gameSettings.BoardSizeX; x++)
        {
            for (int y = 0; y < m_gameSettings.BoardSizeY; y++)
            {
                Cell cell = m_board.GetCell(x, y);
                if (cell != null && cell.Item != null)
                {
                    NormalItem normalItem = cell.Item as NormalItem;
                    if (normalItem != null)
                    {
                        if (!boardCounts.ContainsKey(normalItem.ItemType))
                        {
                            boardCounts[normalItem.ItemType] = 0;
                            firstCellOfType[normalItem.ItemType] = cell;
                        }
                        boardCounts[normalItem.ItemType]++;
                    }
                }
            }
        }

        NormalItem.eNormalType mostCommonType = NormalItem.eNormalType.TYPE_ONE;
        int maxCount = 0;
        foreach (var kvp in boardCounts)
        {
            if (kvp.Value > maxCount)
            {
                maxCount = kvp.Value;
                mostCommonType = kvp.Key;
            }
        }

        return maxCount > 0 ? firstCellOfType[mostCommonType] : null;
    }

    private Cell FindCellWithItemType(NormalItem.eNormalType itemType)
    {
        for (int x = 0; x < m_gameSettings.BoardSizeX; x++)
        {
            for (int y = 0; y < m_gameSettings.BoardSizeY; y++)
            {
                Cell cell = m_board.GetCell(x, y);
                if (cell != null && cell.Item != null)
                {
                    NormalItem normalItem = cell.Item as NormalItem;
                    if (normalItem != null && normalItem.ItemType == itemType)
                    {
                        return cell;
                    }
                }
            }
        }
        return null;
    }

    private Dictionary<NormalItem.eNormalType, int> GetStackItemCounts()
    {
        Dictionary<NormalItem.eNormalType, int> counts = new Dictionary<NormalItem.eNormalType, int>();

        if (_itemStack == null) return counts;

        Item[] stackItems = _itemStack.GetItems();
        if (stackItems == null) return counts;

        foreach (var item in stackItems)
        {
            if (item != null)
            {
                NormalItem normalItem = item as NormalItem;
                if (normalItem != null)
                {
                    if (!counts.ContainsKey(normalItem.ItemType))
                    {
                        counts[normalItem.ItemType] = 0;
                    }
                    counts[normalItem.ItemType]++;
                }
            }
        }

        return counts;
    }

    private Cell FindRandomNonEmptyCell()
    {
        List<Cell> nonEmptyCells = new List<Cell>();

        for (int x = 0; x < m_gameSettings.BoardSizeX; x++)
        {
            for (int y = 0; y < m_gameSettings.BoardSizeY; y++)
            {
                Cell cell = m_board.GetCell(x, y);
                if (cell != null && cell.Item != null)
                {
                    nonEmptyCells.Add(cell);
                }
            }
        }

        if (nonEmptyCells.Count > 0)
        {
            return nonEmptyCells[UnityEngine.Random.Range(0, nonEmptyCells.Count)];
        }

        return null;
    }
}
