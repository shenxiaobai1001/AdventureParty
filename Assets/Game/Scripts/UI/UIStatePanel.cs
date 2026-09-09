using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Role state panel: body attributes, fight attributes, weapon arts; XP progress on select.
/// PropertyPanel/Content/{Power,Tough,Flexible,Accurate}
/// CombatPanel/Content/{ATK,Defense,Perception}
/// WeaponPanel/Content/{Sword,Greatsword,Hammer,HeavyHammer,Axe,HeavyAxe,LongHandled,Wand,Bow,Bolt,Longgun,Shortgun,Shield,Throw,Wushu}
/// SchedulePanel/XPBar/{XPSlider,tx_xp}
/// </summary>
public class UIStatePanel : MonoBehaviour
{
    static readonly Dictionary<string, BodyAttributeType> AttributeNodeMap = new Dictionary<string, BodyAttributeType>(StringComparer.OrdinalIgnoreCase)
    {
        { "Power", BodyAttributeType.Strength },
        { "Tough", BodyAttributeType.Toughness },
        { "Flexible", BodyAttributeType.Agility },
        { "Accurate", BodyAttributeType.Precision },
    };

    static readonly Dictionary<string, FightAttributeType> FightNodeMap = new Dictionary<string, FightAttributeType>(StringComparer.OrdinalIgnoreCase)
    {
        { "ATK", FightAttributeType.Offense },
        { "Defense", FightAttributeType.Defense },
        { "Perception", FightAttributeType.Awareness },
    };

    /// <summary>Hierarchy child name under WeaponPanel/Content → proficiency line.</summary>
    static readonly Dictionary<string, WeaponProficiencyType> WeaponNodeMap = new Dictionary<string, WeaponProficiencyType>(StringComparer.OrdinalIgnoreCase)
    {
        { "Sword", WeaponProficiencyType.Sword },
        { "Greatsword", WeaponProficiencyType.GreatSword },
        { "Hammer", WeaponProficiencyType.Hammer },
        { "HeavyHammer", WeaponProficiencyType.GreatHammer },
        { "Axe", WeaponProficiencyType.Axe },
        { "HeavyAxe", WeaponProficiencyType.GreatAxe },
        { "LongHandled", WeaponProficiencyType.Spear },
        { "Wand", WeaponProficiencyType.Staff },
        { "Bow", WeaponProficiencyType.Bow },
        { "Bolt", WeaponProficiencyType.Crossbow },
        { "Longgun", WeaponProficiencyType.LongGun },
        { "Shortgun", WeaponProficiencyType.ShortGun },
        { "Shield", WeaponProficiencyType.Shield },
        { "Throw", WeaponProficiencyType.Throwing },
        { "Wushu", WeaponProficiencyType.MartialArts },
        { "Dagger", WeaponProficiencyType.Dagger },
    };

    static readonly Color SelectedLabelColor = new Color(1f, 0.85f, 0.35f, 1f);
    static readonly Color NormalLabelColor = Color.white;

    [Header("Optional Overrides")]
    [SerializeField] Transform propertyContent;
    [SerializeField] Transform combatContent;
    [SerializeField] Transform weaponContent;
    [SerializeField] Slider xpSlider;
    [SerializeField] TextMeshProUGUI xpLabel;
    [SerializeField] TextMeshProUGUI scheduleTitle;
    [SerializeField] Button closeButton;

    readonly List<StateRowView> attributeRows = new List<StateRowView>();
    readonly List<StateRowView> fightRows = new List<StateRowView>();
    readonly List<StateRowView> weaponRows = new List<StateRowView>();

    CharacterEntry boundEntry;
    bool isOpen;
    bool rowsBound;
    SelectedKind selectedKind = SelectedKind.None;
    BodyAttributeType selectedAttribute = BodyAttributeType.Strength;
    FightAttributeType selectedFightAttribute;
    WeaponProficiencyType selectedWeapon;

    // Survives Close / reopen within the same play session.
    static SelectedKind s_lastKind = SelectedKind.None;
    static BodyAttributeType s_lastAttribute = BodyAttributeType.Strength;
    static FightAttributeType s_lastFightAttribute;
    static WeaponProficiencyType s_lastWeapon;

    enum SelectedKind
    {
        None,
        Attribute,
        FightAttribute,
        Weapon,
    }

    sealed class StateRowView
    {
        public Transform Root;
        public Button Button;
        public TextMeshProUGUI LevelLabel;
        public TextMeshProUGUI NameLabel;
        public BodyAttributeType? Attribute;
        public FightAttributeType? FightAttribute;
        public WeaponProficiencyType? Weapon;
    }

    void Awake()
    {
        EnsureBound();
        // Open() may SetActive(true) for the first time and invoke Awake mid-call;
        // only auto-hide when we are not already opening.
        if (!isOpen)
            gameObject.SetActive(false);
    }

    void Update()
    {
        if (!isOpen || boundEntry == null)
            return;

        // Keep levels + SchedulePanel XP in sync while a row stays selected.
        RefreshAll();
    }

    void EnsureBound()
    {
        BindReferences();
        if (!rowsBound)
        {
            BindRows();
            rowsBound = true;
        }

        BindButtons();
    }

    void BindReferences()
    {
        if (!propertyContent)
            propertyContent = FindChildByPath("Center/PropertyPanel/Content")
                ?? FindChildByName("PropertyPanel")?.Find("Content");

        if (!combatContent)
            combatContent = FindChildByPath("Center/CombatPanel/Content")
                ?? FindChildByName("CombatPanel")?.Find("Content");

        if (!weaponContent)
            weaponContent = FindChildByPath("Center/WeaponPanel/Content")
                ?? FindChildByName("WeaponPanel")?.Find("Content");

        if (!xpSlider)
        {
            var named = FindChildByName("XPSlider");
            if (named)
                xpSlider = named.GetComponent<Slider>();
        }

        if (!xpSlider)
        {
            var xpBar = FindChildByPath("Center/SchedulePanel/XPBar") ?? FindChildByName("XPBar");
            if (xpBar)
                xpSlider = xpBar.GetComponentInChildren<Slider>(true);
        }

        if (xpSlider)
            xpSlider.interactable = false;

        if (!xpLabel)
            xpLabel = FindNamedText("tx_xp");

        if (!scheduleTitle)
        {
            var schedule = FindChildByPath("Center/SchedulePanel") ?? FindChildByName("SchedulePanel");
            var title = schedule ? schedule.Find("title") : null;
            if (title)
                scheduleTitle = title.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        if (!closeButton)
        {
            var close = FindChildByPath("Center/btn_close") ?? FindChildByName("btn_close");
            if (close)
                closeButton = close.GetComponent<Button>() ?? close.GetComponentInChildren<Button>(true);
        }
    }

    void BindRows()
    {
        attributeRows.Clear();
        fightRows.Clear();
        weaponRows.Clear();

        if (propertyContent)
        {
            foreach (Transform child in propertyContent)
            {
                if (!AttributeNodeMap.TryGetValue(child.name, out var attr))
                    continue;

                attributeRows.Add(CreateRow(child, attr, null, null));
            }
        }

        if (combatContent)
        {
            foreach (Transform child in combatContent)
            {
                if (!FightNodeMap.TryGetValue(child.name, out var fight))
                    continue;

                fightRows.Add(CreateRow(child, null, fight, null));
            }
        }

        if (weaponContent)
        {
            foreach (Transform child in weaponContent)
            {
                if (!WeaponNodeMap.TryGetValue(child.name, out var weapon))
                    continue;

                weaponRows.Add(CreateRow(child, null, null, weapon));
            }
        }
    }

    StateRowView CreateRow(
        Transform root,
        BodyAttributeType? attribute,
        FightAttributeType? fightAttribute,
        WeaponProficiencyType? weapon)
    {
        var row = new StateRowView
        {
            Root = root,
            Attribute = attribute,
            FightAttribute = fightAttribute,
            Weapon = weapon,
            LevelLabel = FindDescLabel(root),
            NameLabel = FindNameLabel(root),
            Button = EnsureFullRowButton(root),
        };

        row.Button.onClick.RemoveAllListeners();
        if (attribute.HasValue)
        {
            var captured = attribute.Value;
            row.Button.onClick.AddListener(() => SelectAttribute(captured));
        }
        else if (fightAttribute.HasValue)
        {
            var captured = fightAttribute.Value;
            row.Button.onClick.AddListener(() => SelectFightAttribute(captured));
        }
        else if (weapon.HasValue)
        {
            var captured = weapon.Value;
            row.Button.onClick.AddListener(() => SelectWeapon(captured));
        }

        return row;
    }

    /// <summary>
    /// Prefab rows only have a small child Button on the name; clicks on "N级" miss it.
    /// Make the whole row root receive clicks.
    /// </summary>
    static Button EnsureFullRowButton(Transform root)
    {
        foreach (var childBtn in root.GetComponentsInChildren<Button>(true))
        {
            if (childBtn.transform == root)
                continue;

            childBtn.onClick.RemoveAllListeners();
            childBtn.enabled = false;
            childBtn.interactable = false;
        }

        var button = root.GetComponent<Button>();
        if (!button)
            button = root.gameObject.AddComponent<Button>();

        var graphic = root.GetComponent<Image>();
        if (!graphic)
        {
            graphic = root.gameObject.AddComponent<Image>();
            graphic.color = new Color(1f, 1f, 1f, 0.01f);
        }

        graphic.raycastTarget = true;
        button.targetGraphic = graphic;
        button.transition = Selectable.Transition.None;
        button.interactable = true;
        return button;
    }

    static TextMeshProUGUI FindDescLabel(Transform root)
    {
        var desc = root.Find("desc");
        if (desc)
            return desc.GetComponent<TextMeshProUGUI>();

        foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (text.name == "desc")
                return text;
        }

        return null;
    }

    static TextMeshProUGUI FindNameLabel(Transform root)
    {
        var button = root.Find("Button");
        if (button)
        {
            var tmp = button.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp)
                return tmp;
        }

        foreach (var text in root.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (text.name == "desc")
                continue;
            return text;
        }

        return null;
    }

    void BindButtons()
    {
        if (!closeButton)
            return;

        closeButton.onClick.RemoveAllListeners();
        closeButton.onClick.AddListener(Close);
    }

    public void Open(CharacterEntry entry)
    {
        if (entry == null)
        {
            Debug.LogWarning("[UIStatePanel] Open ignored — CharacterEntry is null.");
            return;
        }

        EnsureBound();

        // Panel may sit under an inactive parent (e.g. after UI reparents). Bring it onto the live canvas.
        EnsureVisibleOnCanvas();

        if (isOpen && boundEntry == entry)
        {
            RefreshAll();
            return;
        }

        boundEntry = entry;
        boundEntry.EnsureCombatDefaults();
        isOpen = true;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();

        ApplyOpenSelection();
    }

    /// <summary>Restore last pick, or default to 力量 (Strength).</summary>
    void ApplyOpenSelection()
    {
        if (s_lastKind == SelectedKind.Attribute)
            SelectAttribute(s_lastAttribute);
        else if (s_lastKind == SelectedKind.FightAttribute)
            SelectFightAttribute(s_lastFightAttribute);
        else if (s_lastKind == SelectedKind.Weapon)
            SelectWeapon(s_lastWeapon);
        else
            SelectAttribute(BodyAttributeType.Strength);
    }

    void EnsureVisibleOnCanvas()
    {
        Canvas best = null;
        foreach (var c in UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
        {
            if (!c || !c.isActiveAndEnabled)
                continue;
            if (c.renderMode == RenderMode.ScreenSpaceOverlay)
            {
                best = c;
                break;
            }

            best ??= c;
        }

        if (best && transform.parent != best.transform)
            transform.SetParent(best.transform, false);

        // Activate inactive ancestors up to (but not past) the canvas.
        var t = transform;
        while (t)
        {
            if (!t.gameObject.activeSelf)
                t.gameObject.SetActive(true);
            if (best && t == best.transform)
                break;
            t = t.parent;
        }

        transform.localScale = Vector3.one;
    }

    public void Close()
    {
        if (!isOpen)
            return;

        RememberSelection();
        isOpen = false;
        boundEntry = null;
        gameObject.SetActive(false);
    }

    void SelectAttribute(BodyAttributeType type)
    {
        selectedKind = SelectedKind.Attribute;
        selectedAttribute = type;
        RememberSelection();
        RefreshAll();
    }

    void SelectFightAttribute(FightAttributeType type)
    {
        selectedKind = SelectedKind.FightAttribute;
        selectedFightAttribute = type;
        RememberSelection();
        RefreshAll();
    }

    void SelectWeapon(WeaponProficiencyType type)
    {
        selectedKind = SelectedKind.Weapon;
        selectedWeapon = type;
        RememberSelection();
        RefreshAll();
    }

    void RememberSelection()
    {
        s_lastKind = selectedKind;
        s_lastAttribute = selectedAttribute;
        s_lastFightAttribute = selectedFightAttribute;
        s_lastWeapon = selectedWeapon;
    }

    void RefreshAll()
    {
        if (boundEntry == null)
            return;

        EnsureBound();
        boundEntry.EnsureCombatDefaults();
        var profile = boundEntry.combatProficiency;

        foreach (var row in attributeRows)
        {
            if (!row.Attribute.HasValue)
                continue;

            SetLevelLabel(row.LevelLabel, profile.GetAttributeLevel(row.Attribute.Value));
            SetRowSelected(row, selectedKind == SelectedKind.Attribute && row.Attribute.Value == selectedAttribute);
        }

        foreach (var row in fightRows)
        {
            if (!row.FightAttribute.HasValue)
                continue;

            SetLevelLabel(row.LevelLabel, profile.GetFightAttributeLevel(row.FightAttribute.Value));
            SetRowSelected(row, selectedKind == SelectedKind.FightAttribute && row.FightAttribute.Value == selectedFightAttribute);
        }

        foreach (var row in weaponRows)
        {
            if (!row.Weapon.HasValue)
                continue;

            SetLevelLabel(row.LevelLabel, profile.GetWeaponLevel(row.Weapon.Value));
            SetRowSelected(row, selectedKind == SelectedKind.Weapon && row.Weapon.Value == selectedWeapon);
        }

        RefreshXpBar(profile);
    }

    void RefreshXpBar(CombatProficiencyProfile profile)
    {
        if (!xpSlider)
            BindReferences();

        float xpPerLevel = ProficiencyProgression.DefaultXpPerLevel;
        ProficiencyValue value = ProficiencyValue.Default;
        var labelName = "下一级进度";

        switch (selectedKind)
        {
            case SelectedKind.Attribute:
            {
                var entry = profile.GetOrCreateAttribute(selectedAttribute);
                value = entry.value;
                xpPerLevel = CombatProficiencyRuntime.GetAttributeXpPerLevel(selectedAttribute);
                labelName = GetSelectedDisplayName() ?? "属性";
                break;
            }
            case SelectedKind.FightAttribute:
            {
                var entry = profile.GetOrCreateFightAttribute(selectedFightAttribute);
                value = entry.value;
                xpPerLevel = CombatProficiencyRuntime.GetFightAttributeXpPerLevel(selectedFightAttribute);
                labelName = GetSelectedDisplayName() ?? "战斗属性";
                break;
            }
            case SelectedKind.Weapon:
            {
                var entry = profile.GetOrCreateWeapon(selectedWeapon);
                value = entry.value;
                xpPerLevel = CombatProficiencyRuntime.GetWeaponXpPerLevel(selectedWeapon);
                labelName = GetSelectedDisplayName() ?? "武器技艺";
                break;
            }
            case SelectedKind.None:
            default:
                if (xpLabel)
                    xpLabel.text = "0%";
                if (xpSlider)
                {
                    xpSlider.minValue = 0f;
                    xpSlider.maxValue = 1f;
                    xpSlider.SetValueWithoutNotify(0f);
                }

                if (scheduleTitle)
                    scheduleTitle.text = "下一级进度";
                return;
        }

        var progress = ProficiencyProgression.GetProgress01(value, xpPerLevel);
        var required = ProficiencyProgression.GetXpRequiredForNextLevel(value.level, xpPerLevel);

        if (xpSlider)
        {
            xpSlider.minValue = 0f;
            xpSlider.maxValue = 1f;
            xpSlider.wholeNumbers = false;
            xpSlider.SetValueWithoutNotify(progress);
            // Force layout rebuild — Fill anchors can stay stale after first bind.
            LayoutRebuilder.ForceRebuildLayoutImmediate(xpSlider.transform as RectTransform);
        }

        if (xpLabel)
            xpLabel.text = $"{Mathf.RoundToInt(progress * 100f)}%";

        if (scheduleTitle)
            scheduleTitle.text = $"{labelName} · 下一级 ({Mathf.FloorToInt(value.xp)}/{Mathf.CeilToInt(required)})";
    }

    string GetSelectedDisplayName()
    {
        switch (selectedKind)
        {
            case SelectedKind.Attribute:
                foreach (var row in attributeRows)
                {
                    if (row.Attribute == selectedAttribute)
                        return ReadRowName(row);
                }

                break;
            case SelectedKind.FightAttribute:
                foreach (var row in fightRows)
                {
                    if (row.FightAttribute == selectedFightAttribute)
                        return ReadRowName(row);
                }

                break;
            case SelectedKind.Weapon:
                foreach (var row in weaponRows)
                {
                    if (row.Weapon == selectedWeapon)
                        return ReadRowName(row);
                }

                break;
        }

        return null;
    }

    static string ReadRowName(StateRowView row)
    {
        if (row?.NameLabel && !string.IsNullOrWhiteSpace(row.NameLabel.text))
            return row.NameLabel.text.Trim();
        return row?.Root ? row.Root.name : null;
    }

    static void SetRowSelected(StateRowView row, bool selected)
    {
        var color = selected ? SelectedLabelColor : NormalLabelColor;
        if (row.NameLabel)
            row.NameLabel.color = color;
        if (row.LevelLabel)
            row.LevelLabel.color = color;
    }

    static void SetLevelLabel(TextMeshProUGUI label, float level)
    {
        if (!label)
            return;

        label.text = $"{Mathf.FloorToInt(level)}级";
    }

    Transform FindChildByPath(string path)
    {
        return transform.Find(path);
    }

    Transform FindChildByName(string objectName)
    {
        foreach (var child in GetComponentsInChildren<Transform>(true))
        {
            if (child.name == objectName)
                return child;
        }

        return null;
    }

    TextMeshProUGUI FindNamedText(string objectName)
    {
        foreach (var text in GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            if (text.name == objectName)
                return text;
        }

        return null;
    }
}
