using UnityEngine;
using UnityEngine.UI;

public class UIPanelMain : MonoBehaviour, IMenu
{
    [SerializeField] private Button btnMoves;
    [SerializeField] private Button btnAutoplay;
    [SerializeField] private Button btnAutoLose;
    [SerializeField] private Button btnTimeAttack;

    private UIMainManager m_mngr;

    private void Awake()
    {
        if (btnMoves != null)
        {
            btnMoves.onClick.AddListener(OnClickMoves);
        }
        else
        {
            Debug.LogError("UIPanelMain: btnMoves is not assigned in Inspector!");
        }

        if (btnAutoplay != null)
        {
            btnAutoplay.onClick.AddListener(OnClickAutoplay);
        }
        else
        {
            Debug.LogError("UIPanelMain: btnAutoplay is not assigned in Inspector!");
        }
        if (btnAutoLose != null)
        {
            btnAutoLose.onClick.AddListener(OnClickAutoLose);
        }
        else
        {
            Debug.LogError("UIPanelMain: btnAutoLose is not assigned in Inspector!");
        }

        if (btnTimeAttack != null)
        {
            btnTimeAttack.onClick.AddListener(OnClickTimeAttack);
        }
        else
        {
            Debug.LogError("UIPanelMain: btnTimeAttack is not assigned in Inspector!");
        }
    }
    
    private void OnDestroy()
    {
        if (btnMoves) btnMoves.onClick.RemoveAllListeners();
        if (btnAutoplay) btnAutoplay.onClick.RemoveAllListeners();
        if (btnAutoLose) btnAutoLose.onClick.RemoveAllListeners();
        if (btnTimeAttack) btnTimeAttack.onClick.RemoveAllListeners();
    }

    public void Setup(UIMainManager mngr)
    {
        m_mngr = mngr;
    }

    private void OnClickTimer()
    {
        m_mngr.LoadLevelTimer();
    }

    private void OnClickMoves()
    {
        m_mngr.LoadLevelMoves();
    }

    private void OnClickAutoplay()
    {
        m_mngr.LoadLevelAutoplay();
    }
    private void OnClickAutoLose()
    {
        m_mngr.LoadLevelAutoLose();
    }

    private void OnClickTimeAttack()
    {
        m_mngr.LoadLevelTimeAttack();
    }

    public void Show()
    {
        gameObject.SetActive(true);
    }

    public void Hide()
    {
        gameObject.SetActive(false);
    }
}
