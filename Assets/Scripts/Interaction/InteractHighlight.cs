using System.Collections.Generic;
using System.Reflection;
using TMPro;
using UnityEngine;

// A white pixel outline around this object, plus a floating "[Space] Buy X - 500 scrap" label,
// while the player is in its trigger. Put it on the same object as the trigger collider
// (wall buy, soda, mystery box, door, power switch).
[DisallowMultipleComponent]
public class InteractHighlight : MonoBehaviour
{
    [Header("Outline")]
    [SerializeField] private Color outlineColor = Color.white;
    [Tooltip("Outline thickness in screen pixels of the game's 640x360 pixel-perfect view.")]
    [SerializeField] private float thicknessPixels = 1f;
    [Tooltip("Pixel Perfect Camera's Assets Pixels Per Unit (32).")]
    [SerializeField] private float screenPixelsPerUnit = 32f;
    [SerializeField] private bool pulse = true;
    [SerializeField] private float pulseSpeed = 5f;
    [Range(0f, 1f)][SerializeField] private float pulseMinAlpha = 0.45f;

    [Header("Label")]
    [SerializeField] private bool showLabel = true;
    [SerializeField] private string interactKey = "Space";
    [Tooltip("Leave empty to build the text from the object (name and cost).")]
    [SerializeField] private string customText = "";
    [Tooltip("Empty = loads \"PixelifySans-Bold SDF\" from a Resources folder.")]
    [SerializeField] private TMP_FontAsset labelFont;
    private const string DefaultFontName = "PixelifySans-Bold SDF";
    [SerializeField] private float labelFontSize = 3.5f;
    [Tooltip("Gap between the top of the object and the label, in world units.")]
    [SerializeField] private float labelGap = 0.2f;

    // Copies use the same sorting layer/order as the object (so the floor never covers them)
    // and sit slightly farther from the camera, which makes them draw just behind it.
    private const float BehindOffset = 0.01f;

    private static readonly Vector2[] Directions =
    {
        new Vector2( 1, 0), new Vector2(-1, 0), new Vector2(0,  1), new Vector2(0, -1),
        new Vector2( 1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1),
    };

    private readonly List<(SpriteRenderer src, SpriteRenderer copy)> parts = new List<(SpriteRenderer, SpriteRenderer)>();
    private TextMeshPro label;
    private MonoBehaviour target;   // the wall buy / soda / box... script on this object
    private int playerContacts;
    private bool shown;

    private void Awake()
    {
        target = FindTarget();
        BuildOutline();
        if (showLabel) BuildLabel();
        SetShown(false);
    }

    private void OnDisable()
    {
        playerContacts = 0;
        SetShown(false);
    }

    private void OnDestroy()
    {
        // the label isn't a child (so it doesn't inherit the object's 3x scale): clean it up here
        if (label != null) Destroy(label.gameObject);
    }

    // --- Player in range ---
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponent<Spaceman>() == null) return;
        playerContacts++;
        SetShown(true);
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponent<Spaceman>() == null) return;
        playerContacts = Mathf.Max(0, playerContacts - 1);
        if (playerContacts == 0) SetShown(false);
    }

    private void SetShown(bool on)
    {
        shown = on;
        foreach (var (_, copy) in parts)
            if (copy != null) copy.enabled = on;
        if (label != null) label.GetComponent<MeshRenderer>().enabled = on;
        if (on) LateUpdate();   // right sprite and alpha on the first frame
    }

    private void LateUpdate()
    {
        if (!shown) return;

        float a = pulse
            ? Mathf.Lerp(pulseMinAlpha, 1f, 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed))
            : 1f;

        // keep the copies in step with animation / flipping
        foreach (var (src, copy) in parts)
        {
            if (src == null || copy == null) continue;
            copy.sprite = src.sprite;
            copy.flipX = src.flipX;
            copy.flipY = src.flipY;
            copy.enabled = src.enabled && src.gameObject.activeInHierarchy;
            copy.color = new Color(1f, 1f, 1f, a);
        }

        if (label != null)
        {
            label.text = LabelText();
            label.transform.position = LabelPosition();
        }
    }

    // --- Outline: 8 flat-white copies of the sprite, each nudged a pixel out ---
    private void BuildOutline()
    {
        Shader shader = Shader.Find("RoboRaiders/InteractOutline");
        if (shader == null)
        {
            Debug.LogWarning("[InteractHighlight] Can't find the outline shader. Is InteractOutline.shader in Assets/Resources?", this);
            return;
        }
        Material mat = new Material(shader) { color = outlineColor };

        foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr.sprite == null) continue;
            // same thickness on screen no matter how big the sprite's art pixels are:
            // world size first, then undo the object's scale since the copy is its child
            float world = thicknessPixels / screenPixelsPerUnit;
            Vector3 scale = sr.transform.lossyScale;
            float stepX = world / Mathf.Max(0.0001f, Mathf.Abs(scale.x));
            float stepY = world / Mathf.Max(0.0001f, Mathf.Abs(scale.y));
            foreach (Vector2 dir in Directions)
            {
                GameObject go = new GameObject("Outline");
                go.transform.SetParent(sr.transform, false);
                go.transform.localPosition = new Vector3(dir.x * stepX, dir.y * stepY, BehindOffset);
                SpriteRenderer copy = go.AddComponent<SpriteRenderer>();
                copy.sharedMaterial = mat;
                copy.sortingLayerID = sr.sortingLayerID;
                copy.sortingOrder = sr.sortingOrder;
                copy.drawMode = sr.drawMode;
                copy.size = sr.size;
                parts.Add((sr, copy));
            }
        }

        if (parts.Count == 0)
            Debug.LogWarning("[InteractHighlight] No sprite to outline on this object.", this);
    }

    // --- Label ---
    private void BuildLabel()
    {
        GameObject go = new GameObject($"{name} Label");
        label = go.AddComponent<TextMeshPro>();
        TMP_FontAsset font = labelFont != null ? labelFont : Resources.Load<TMP_FontAsset>(DefaultFontName);
        if (font != null) label.font = font;
        else Debug.LogWarning($"[InteractHighlight] No label font. Move '{DefaultFontName}' into Assets/Resources " +
                              "or set Label Font. TextMeshPro's default font is broken in this project (shows pink).", this);
        label.fontSize = labelFontSize;
        label.alignment = TextAlignmentOptions.Bottom;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = Color.white;
        label.outlineWidth = 0.25f;                       // dark edge so it reads on any floor
        label.outlineColor = new Color32(0, 0, 0, 255);
        label.rectTransform.pivot = new Vector2(0.5f, 0f);
        label.rectTransform.sizeDelta = new Vector2(12f, 1f);

        // draw on top of everything in the world
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        SortingLayer[] layers = SortingLayer.layers;
        if (layers.Length > 0) mr.sortingLayerID = layers[layers.Length - 1].id;
        mr.sortingOrder = 1000;
    }

    private Vector3 LabelPosition()
    {
        Bounds b = default;
        bool has = false;
        foreach (var (src, _) in parts)
        {
            if (src == null) continue;
            if (!has) { b = src.bounds; has = true; }
            else b.Encapsulate(src.bounds);
        }
        if (!has)
        {
            Collider2D col = GetComponent<Collider2D>();
            if (col != null) { b = col.bounds; has = true; }
        }
        Vector3 top = has ? new Vector3(b.center.x, b.max.y, 0f) : transform.position;
        return top + Vector3.up * labelGap;
    }

    // Short versions of what each script prints to the Console when you walk up
    private string LabelText()
    {
        string key = $"[{interactKey}]";
        if (!string.IsNullOrEmpty(customText)) return $"{key} {customText}";

        switch (target)
        {
            case wallbuy_script _:
                return $"{key} Buy {Get("weaponName", "weapon")} - {Get("wall_buy_cost", 0)} scrap";

            case soda_script s:
                return $"{key} {s.perkName} - {s.sodaCost} scrap";

            case Mysterybox_script m:
                if (m.isUsed && Get("claimExpireTime", 0f) > 0f) return $"{key} Take {m.wpn_name}";
                if (m.isUsed) return "Rolling...";
                if (m.nextMysteryBoxTime > Time.time) return "Mystery Box cooling down";
                return $"{key} Mystery Box - {Get("mysterybox_cost", 0)} scrap";

            case Door_Purchase_Script _:
                return $"{key} Clear area - {Get("scrapCost", 0)} scrap";

            case PowerSwitch_Script p:
                if (p.PowerSwitchEnabled) return "Power is on";
                if (p.Power_Switch_Pieces_Collected < p.Power_Switch_Pieces_Max)
                    return $"Power parts {p.Power_Switch_Pieces_Collected}/{p.Power_Switch_Pieces_Max}";
                return $"{key} Turn on the power";
        }
        return $"{key} Interact";
    }

    private MonoBehaviour FindTarget()
    {
        foreach (MonoBehaviour mb in GetComponents<MonoBehaviour>())
            if (mb is wallbuy_script || mb is soda_script || mb is Mysterybox_script ||
                mb is Door_Purchase_Script || mb is PowerSwitch_Script)
                return mb;
        return null;
    }

    // Reads a private field (cost, name...) off that script without having to edit it
    private T Get<T>(string field, T fallback)
    {
        if (target == null) return fallback;
        FieldInfo f = target.GetType().GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        return f != null && f.GetValue(target) is T v ? v : fallback;
    }
}