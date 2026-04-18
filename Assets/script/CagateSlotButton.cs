using UnityEngine;
using UnityEngine.UI;

public sealed class CagateSlotButton : MonoBehaviour
{
    [SerializeField] private CagateSlotController controller;
    [SerializeField] private int buttonKey;

    private Button _button;

    private void Awake()
    {
        _button = GetComponent<Button>();
        if (controller == null) controller = FindObjectOfType<CagateSlotController>();
    }

    private void Start()
    {
        if (_button != null)
            _button.onClick.AddListener(OnClick);
    }

    private void OnDestroy()
    {
        if (_button != null)
            _button.onClick.RemoveListener(OnClick);
    }

    private void Update()
    {
        if (_button != null && controller != null)
            _button.interactable = controller.IsConnected;
    }

    private void OnClick()
    {
        if (controller != null)
            controller.SendButtonPress(buttonKey);
    }

    public void SetKey(int key) { buttonKey = key; }
    public void SetController(CagateSlotController c) { controller = c; }
}
