using System;
using UnityEngine;
using DG.Tweening;

[Serializable]
public class Item
{
    public Cell Cell { get; private set; }
    
    public Cell OriginalCell { get; set; } 

    public Transform View { get; private set; }

    private Tween _moveTween;


    public virtual void SetView()
    {
        string prefabname = GetPrefabName();

        if (!string.IsNullOrEmpty(prefabname))
        {
            GameObject prefab = Resources.Load<GameObject>(prefabname);
            if (prefab)
            {
                View = GameObject.Instantiate(prefab).transform;
            }
        }
    }

    protected virtual string GetPrefabName() { return string.Empty; }

    public virtual void SetCell(Cell cell)
    {
        Cell = cell;
    }

    internal void AnimationMoveToPosition()
    {
        if (View == null) return;

        View.DOMove(Cell.transform.position, 0.2f);
    }

    public void SetViewPosition(Vector3 pos)
    {
        if (View)
        {
            View.position = pos;
        }
    }

    public void AnimateMoveToStack(Vector3 targetPosition, float duration = 0.4f, Action onComplete = null)
    {
        if (View == null) return;

        _moveTween?.Kill();

        Vector3 originalScale = View.localScale;

        Sequence sequence = DOTween.Sequence();

        sequence.Append(View.DOScale(originalScale * 1.2f, 0.1f));

        sequence.Append(View.DOMove(targetPosition, duration).SetEase(Ease.OutQuad));

        sequence.Join(View.DOScale(originalScale, duration * 0.5f).SetEase(Ease.OutBack));

        if (onComplete != null)
        {
            sequence.OnComplete(() => onComplete());
        }

        _moveTween = sequence;
    }

    public void SetViewRoot(Transform root)
    {
        if (View)
        {
            View.SetParent(root);
        }
    }

    public void SetSortingLayerHigher()
    {
        if (View == null) return;

        SpriteRenderer sp = View.GetComponent<SpriteRenderer>();
        if (sp)
        {
            sp.sortingOrder = 1;
        }
    }


    public void SetSortingLayerLower()
    {
        if (View == null) return;

        SpriteRenderer sp = View.GetComponent<SpriteRenderer>();
        if (sp)
        {
            sp.sortingOrder = 0;
        }

    }

    internal void ShowAppearAnimation()
    {
        if (View == null) return;

        Vector3 scale = View.localScale;
        View.localScale = Vector3.one * 0.1f;
        View.DOScale(scale, 0.1f);
    }

    internal virtual bool IsSameType(Item other)
    {
        return false;
    }

    internal virtual void ExplodeView()
    {
        if (View)
        {
            _moveTween?.Kill();
            _moveTween = null;
            View.DOKill();
            
            View.DOScale(0.1f, 0.1f).OnComplete(
                () =>
                {
                    GameObject.Destroy(View.gameObject);
                    View = null;
                }
                );
        }
    }
    
    internal void AnimateForHint()
    {
        if (View)
        {
            View.DOPunchScale(View.localScale * 0.1f, 0.1f).SetLoops(-1);
        }
    }

    internal void StopAnimateForHint()
    {
        if (View)
        {
            View.DOKill();
        }
    }

    internal void Clear()
    {
        Cell = null;

        _moveTween?.Kill();
        _moveTween = null;

        if (View)
        {
            View.DOKill(); // Kill all tweens on this view
            GameObject.Destroy(View.gameObject);
            View = null;
        }
    }
}
