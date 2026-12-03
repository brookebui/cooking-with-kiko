using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

public enum KikoCue { Tip, LookHere, Careful, Unsure }

public sealed class KikoCardMascot : MonoBehaviour
{
    private const float Height = 74f;
    private readonly Dictionary<string, JObject> states = new Dictionary<string, JObject>();
    private readonly RawImage[] eyes = new RawImage[2];
    private readonly Vector2[] eyeCenters = new Vector2[2];
    private JObject data;
    private JObject state;
    private RectTransform body;
    private RectTransform hat;
    private Text glyph;
    private Texture2D openEye;
    private Texture2D happyEye;
    private float unit;
    private float elapsed;
    private float blinkAt;
    private string recipeState;

    public void Initialize(Material material, Font font)
    {
        data = ReadData("kiko-states");
        JObject geometry = ReadData("kiko-geometry");
        foreach (JObject definition in data["states"])
            states.Add((string)definition["id"], definition);

        unit = Height / (float)data["defaults"]["figmaUnitsPerKikoHeight"];
        Vector2 bodyPivot = Point(geometry["parts"]["body"]["pivot"]);
        Vector2 hatPivot = Point(geometry["groups"]["hat"]["pivot"]);
        body = Group("Body pivot", transform, Vector2.zero);
        AddPart("Body", geometry["parts"]["body"], bodyPivot, body, material);
        hat = Group("Hat pivot", body, ToCanvas(hatPivot - bodyPivot));
        AddPart("HatBand", geometry["parts"]["hat.band"], hatPivot, hat, material);
        AddPart("HatCrown", geometry["parts"]["hat.crown"], hatPivot, hat, material);
        for (int i = 0; i < eyes.Length; i++)
        {
            eyes[i] = AddPart("Eye", geometry["parts"][i == 0 ? "eyeL" : "eyeR"], bodyPivot, body, material);
            eyeCenters[i] = eyes[i].rectTransform.anchoredPosition;
        }
        openEye = (Texture2D)eyes[0].texture;
        happyEye = Resources.Load<Texture2D>("Kiko/HappyEye");

        var glyphHost = new GameObject("Reaction glyph", typeof(RectTransform), typeof(Text));
        glyphHost.transform.SetParent(transform, false);
        glyph = glyphHost.GetComponent<Text>();
        glyph.rectTransform.anchoredPosition = new Vector2(53f, 50f);
        glyph.rectTransform.sizeDelta = new Vector2(29f, 34f);
        glyph.material = material;
        glyph.font = font;
        glyph.fontSize = 25;
        glyph.fontStyle = FontStyle.Bold;
        glyph.color = ColorFrom(ReadData("kiko-tokens"), "royal");
        glyph.alignment = TextAnchor.MiddleCenter;
        glyph.raycastTarget = false;
        ShowRecipeStep(0);
    }

    public void ShowRecipeStep(int step, bool finished = false)
    {
        recipeState = step == 3 && finished ? "idle" : (step == 1 || step == 3) ? "careful" : "tip";
        if (state == null || (string)state["id"] != "stepDone")
            Enter(recipeState);
    }

    public void ShowCue(KikoCue cue)
    {
        string id = cue switch
        {
            KikoCue.LookHere => "lookAt",
            KikoCue.Careful => "careful",
            KikoCue.Unsure => "unsure",
            _ => "tip"
        };
        recipeState = id;
        if (state == null || (string)state["id"] != id)
            Enter(id);
    }

    public void ReactToCompletion() => Enter("stepDone");

    private void Enter(string id)
    {
        state = states[id];
        elapsed = 0f;
        JToken blink = data["defaults"]["blink"];
        blinkAt = UnityEngine.Random.Range((float)blink["intervalMin"], (float)blink["intervalMax"]) *
                  ((float?)state["eyes"]["blinkIntervalScale"] ?? 1f);
    }

    private void Update()
    {
        if (state == null)
            return;

        elapsed += Time.unscaledDeltaTime;
        if ((string)state["type"] == "oneShot" && elapsed >= (float)state["duration"])
            Enter(recipeState);

        JToken loop = state["loop"];
        float bob = Wave(loop?["bob"], "amp", elapsed);
        float sway = Wave(loop?["sway"], "deg", elapsed, 0.7f);
        float breathe = Wave(loop?["breathe"], "sy", elapsed);
        body.anchoredPosition = new Vector2(Sample("body.x", 0f), -Sample("body.y", 0f) - bob) * Height;
        body.localRotation = Quaternion.Euler(0f, 0f, Sample("body.rot", 0f) + sway);
        body.localScale = new Vector3(Sample("body.sx", 1f) * (1f - breathe * 0.5f),
            Sample("body.sy", 1f) * (1f + breathe), 1f);
        JToken follow = data["defaults"]["hatFollowThrough"];
        hat.localPosition = new Vector3(hat.anchoredPosition.x, hatBaseY - Height *
            (Sample("hat.y", 0f) + Wave(loop?["bob"], "amp", elapsed - (float)follow["loopPhaseLagSeconds"]) - bob), 0f);
        hat.localRotation = Quaternion.Euler(0f, 0f, Sample("hat.rot", 0f) +
            (float)follow["loopRotMultiplier"] * Wave(loop?["sway"], "deg", elapsed - (float)follow["loopRotLagSeconds"], 0.7f));

        JToken eyeSettings = state["eyes"];
        JToken moment = eyeSettings["moment"];
        string eyeSet = moment != null && elapsed >= (float)moment["from"] && elapsed <= (float)moment["to"]
            ? (string)moment["set"] : (string)eyeSettings["set"];
        JToken expression = data["eyeSets"][eyeSet];
        JToken blink = data["defaults"]["blink"];
        float close = (float)blink["close"], hold = (float)blink["hold"], open = (float)blink["open"];
        bool canBlink = (bool?)eyeSettings["blink"] == true && eyeSet != "happy";
        if (elapsed > blinkAt + close + hold + open + (float)blink["eyeOffsetSeconds"])
            blinkAt = elapsed + UnityEngine.Random.Range((float)blink["intervalMin"], (float)blink["intervalMax"]) *
                ((float?)eyeSettings["blinkIntervalScale"] ?? 1f);

        for (int i = 0; i < eyes.Length; i++)
        {
            RawImage eye = eyes[i];
            eye.texture = eyeSet == "happy" ? happyEye : openEye;
            eye.rectTransform.anchoredPosition = eyeCenters[i] + new Vector2((float)expression["offset"][0], -(float)expression["offset"][1]) * Height;
            float blinkTime = elapsed - blinkAt - i * (float)blink["eyeOffsetSeconds"];
            float blinkScale = !canBlink || blinkTime < 0f ? 1f :
                blinkTime < close ? Mathf.Lerp(1f, 0.1f, blinkTime / close) :
                blinkTime < close + hold ? 0.1f : Mathf.Lerp(0.1f, 1f, (blinkTime - close - hold) / open);
            eye.rectTransform.localScale = new Vector3(eyeSet == "happy" ? 128f / 76f : (float?)expression["scaleX"] ?? 1f,
                blinkScale * ((float?)eyeSettings["override"]?["scaleY"] ?? (float?)expression["scaleY"] ?? 1f), 1f);
        }

        string mark = (string)state["glyph"];
        string reaction = elapsed < ((float?)state["glyphAt"] ?? 0f) ? "" : mark == "check" ? "✓" : mark == "exclaim" ? "!" :
            mark == "question" ? "?" : mark == "arrow" ? "↓" : "";
        if (glyph.text != reaction)
            glyph.text = reaction;
    }

    private float hatBaseY;

    private RawImage AddPart(string name, JToken part, Vector2 pivot, Transform parent, Material material)
    {
        Vector2 size = Point(part["size"]);
        var piece = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        piece.transform.SetParent(parent, false);
        var image = piece.GetComponent<RawImage>();
        image.texture = Resources.Load<Texture2D>("Kiko/" + name);
        image.material = material;
        image.raycastTarget = false;
        image.rectTransform.sizeDelta = size * unit;
        image.rectTransform.anchoredPosition = ToCanvas(Point(part["offset"]) + size * 0.5f - pivot);
        return image;
    }

    private RectTransform Group(string name, Transform parent, Vector2 position)
    {
        var group = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        group.SetParent(parent, false);
        group.anchoredPosition = position;
        if (parent == body)
            hatBaseY = position.y;
        return group;
    }

    private float Sample(string key, float rest)
    {
        if (!(state["tracks"]?[key] is JArray keys))
            return (float?)state["hold"]?[key] ?? rest;
        for (int i = 1; i < keys.Count; i++)
        {
            JToken right = keys[i];
            if (elapsed > (float)right[0])
                continue;
            JToken left = keys[i - 1];
            float t = Mathf.InverseLerp((float)left[0], (float)right[0], elapsed);
            JToken curve = data["easings"][((right is JArray values && values.Count > 2) ? (string)values[2] : null) ?? "linear"]?["cubicBezier"];
            if (curve != null && t > 0f && t < 1f)
            {
                float low = 0f, high = 1f;
                for (int j = 0; j < 12; j++)
                {
                    float middle = (low + high) * 0.5f;
                    if (Bezier(middle, (float)curve[0], (float)curve[2]) < t)
                        low = middle;
                    else
                        high = middle;
                }
                t = Bezier((low + high) * 0.5f, (float)curve[1], (float)curve[3]);
            }
            return Mathf.LerpUnclamped((float)left[1], (float)right[1], t);
        }
        return (float)keys.Last[1];
    }

    private static float Bezier(float t, float a, float b)
    {
        float u = 1f - t;
        return 3f * u * u * t * a + 3f * u * t * t * b + t * t * t;
    }

    private static float Wave(JToken wave, string amplitude, float time, float phase = 0f) =>
        wave == null ? 0f : (float)wave[amplitude] * Mathf.Sin(2f * Mathf.PI * time / (float)wave["period"] + phase);

    private static Vector2 Point(JToken pair) => new Vector2((float)pair[0], (float)pair[1]);
    private Vector2 ToCanvas(Vector2 point) => new Vector2(point.x, -point.y) * unit;

    public static JObject ReadData(string name) =>
        JObject.Parse(Resources.Load<TextAsset>("Kiko/" + name).text);

    public static Color ColorFrom(JObject tokens, string name)
    {
        ColorUtility.TryParseHtmlString((string)tokens["color"][name], out Color color);
        return color;
    }
}
