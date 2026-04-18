using UnityEngine;
using UnityEngine.UI;

[System.Serializable]
public struct SlotButtonDef
{
    public string label;
    public int key;
}

public sealed class SlotPanelsBuilder : MonoBehaviour
{
    [SerializeField] private CagateSlotController controller;
    [SerializeField] private float canvasScale = 0.001f;
    [SerializeField] private float panelSpacing = 120f;
    [SerializeField] private float buttonWidth = 100f;
    [SerializeField] private float buttonHeight = 50f;
    [SerializeField] private int fontSize = 24;

    [SerializeField] private SlotButtonDef[] row1Buttons = new SlotButtonDef[]
    {
        new SlotButtonDef { label = "COLLECT", key = 1 },
        new SlotButtonDef { label = "SERVICE", key = 2 },
        new SlotButtonDef { label = "BET", key = 3 },
        new SlotButtonDef { label = "MAX BET", key = 4 }
    };

    [SerializeField] private SlotButtonDef[] row2Buttons = new SlotButtonDef[]
    {
        new SlotButtonDef { label = "SELECT GAME", key = 5 },
        new SlotButtonDef { label = "HOLD 1", key = 6 },
        new SlotButtonDef { label = "HOLD 2", key = 7 },
        new SlotButtonDef { label = "HOLD 3", key = 8 },
        new SlotButtonDef { label = "HOLD 4", key = 9 },
        new SlotButtonDef { label = "HOLD 5", key = 10 },
        new SlotButtonDef { label = "AUTO START", key = 11 },
        new SlotButtonDef { label = "INFO", key = 12 },
        new SlotButtonDef { label = "START", key = 0 }
    };

    private void Start()
    {
        if (controller == null) controller = FindObjectOfType<CagateSlotController>();
        Build();
    }

    private void Build()
    {
        GameObject root = new GameObject("SlotPanelsCanvas");
        root.transform.SetParent(transform);

        Canvas canvas = root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = Camera.main;

        RectTransform canvasRt = root.GetComponent<RectTransform>();
        canvasRt.localScale = Vector3.one * canvasScale;
        canvasRt.sizeDelta = new Vector2(800, 300);
        canvasRt.anchoredPosition3D = Vector3.zero;

        root.AddComponent<CanvasScaler>().dynamicPixelsPerUnit = 100f;
        root.AddComponent<GraphicRaycaster>();

        SlotButtonDef[] row1 = GetRow1();
        SlotButtonDef[] row2 = GetRow2();

        if (row1 != null && row1.Length > 0)
        {
            BuildPanel(root.transform, "Panel1", row1, panelSpacing * 0.5f);
        }

        if (row2 != null && row2.Length > 0)
        {
            BuildPanel(root.transform, "Panel2", row2, -panelSpacing * 0.5f);
        }
    }

    private SlotButtonDef[] GetRow1()
    {
        if (row1Buttons != null && row1Buttons.Length > 0) return row1Buttons;
        return new[]
        {
            new SlotButtonDef { label = "COLLECT", key = 1 },
            new SlotButtonDef { label = "SERVICE", key = 2 },
            new SlotButtonDef { label = "BET", key = 3 },
            new SlotButtonDef { label = "MAX BET", key = 4 }
        };
    }

    private SlotButtonDef[] GetRow2()
    {
        if (row2Buttons != null && row2Buttons.Length > 0) return row2Buttons;
        return new[]
        {
            new SlotButtonDef { label = "SELECT GAME", key = 5 },
            new SlotButtonDef { label = "HOLD 1", key = 6 },
            new SlotButtonDef { label = "HOLD 2", key = 7 },
            new SlotButtonDef { label = "HOLD 3", key = 8 },
            new SlotButtonDef { label = "HOLD 4", key = 9 },
            new SlotButtonDef { label = "HOLD 5", key = 10 },
            new SlotButtonDef { label = "AUTO START", key = 11 },
            new SlotButtonDef { label = "INFO", key = 12 },
            new SlotButtonDef { label = "START", key = 0 }
        };
    }

    private void BuildPanel(Transform parent, string panelName, SlotButtonDef[] buttons, float y)
    {
        GameObject panelGo = new GameObject(panelName);
        panelGo.transform.SetParent(parent, false);

        RectTransform panelRt = panelGo.AddComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(0.5f, 0.5f);
        panelRt.anchorMax = new Vector2(0.5f, 0.5f);
        panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.anchoredPosition = new Vector2(0, y);
        panelRt.sizeDelta = new Vector2(buttons.Length * (buttonWidth + 8), buttonHeight + 16);

        HorizontalLayoutGroup layout = panelGo.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 8f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        for (int i = 0; i < buttons.Length; i++)
        {
            CreateButton(panelGo.transform, buttons[i].label, buttons[i].key);
        }
    }

    private void CreateButton(Transform parent, string label, int key)
    {
        GameObject go = new GameObject("Btn_" + label.Replace(" ", "_"));
        go.transform.SetParent(parent, false);

        RectTransform rt = go.AddComponent<RectTransform>();
        rt.sizeDelta = new Vector2(buttonWidth, buttonHeight);

        Image img = go.AddComponent<Image>();
        img.color = new Color(0.95f, 0.95f, 0.95f, 1f);

        Button btn = go.AddComponent<Button>();

        GameObject textGo = new GameObject("Text");
        textGo.transform.SetParent(go.transform, false);

        RectTransform textRt = textGo.AddComponent<RectTransform>();
        textRt.anchorMin = Vector2.zero;
        textRt.anchorMax = Vector2.one;
        textRt.offsetMin = Vector2.zero;
        textRt.offsetMax = Vector2.zero;

        Text text = textGo.AddComponent<Text>();
        text.text = label;
        text.fontSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.black;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
        if (font != null) text.font = font;

        CagateSlotButton slotBtn = go.AddComponent<CagateSlotButton>();
        slotBtn.SetKey(key);
        slotBtn.SetController(controller);
    }
}
