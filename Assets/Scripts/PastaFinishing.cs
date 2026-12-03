using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

public sealed class PastaFinishing
{
    private enum Stage
    {
        WaitingForZest, Juice, WaitingForPasta, SaveWater, Scoop, CarryToSink, Drain, Dress, ShowToss, Toss, TossFeedback, Finish, Served
    }

    private const float HopDuration = 0.60f;
    private const string TossTechnique = "Slide the tongs under a small bundle. Lift and fold it over. " +
        "If it looks dry, add a splash of pasta water.";

    private readonly RecipeCard recipe;
    private readonly Transform lemon;
    private readonly Transform pot;
    private readonly Transform water;
    private readonly Transform noodles;
    private readonly PotFilling filling;
    private readonly Transform cup;
    private readonly Transform oil;
    private readonly Transform parmesan;
    private readonly Transform grater;
    private readonly Vector3 graterRest;
    private readonly Quaternion graterRotation;
    private readonly Transform pepper;
    private readonly Transform bowl;
    private readonly Transform juiceBowl;
    private readonly Transform colander;
    private readonly Vector3 colanderRest;
    private readonly Transform juice;
    private readonly Transform reservedWater;
    private readonly Transform leftHalf;
    private readonly Transform rightHalf;
    private readonly Transform knife;
    private readonly Transform tongs;
    private readonly Transform[] tongArms = new Transform[2];
    private readonly Vector3 tongsRest = new Vector3(0.405f, 0.919f, 0.26f);
    private readonly List<Transform> liftedStrands = new List<Transform>();
    private Material noodleGlaze;
    private readonly Transform zest;
    private readonly Transform garnish;
    private readonly Transform groundPepper;
    private readonly GameObject station;
    private readonly LineRenderer stream;
    private readonly LineRenderer cupHalo;
    private readonly LineRenderer colanderHalo;
    private readonly Material liquidMaterial;
    private readonly List<Object> resources = new List<Object>();
    private readonly Vector3 lemonRest;
    private readonly Vector3 cupRest;
    private readonly Vector3 oilRest;
    private readonly Vector3 parmesanRest;
    private readonly Vector3 pepperRest;
    private readonly Vector3 bowlRest;
    private readonly Quaternion potRotation;
    private Vector3 potStart;
    private Vector3 pourStart;
    private Quaternion pourRotation;
    private bool potWasHeld;
    private bool needsDrainRetry;
    private bool gripWasHeld;
    private bool reachingWithTongs;
    private bool tossing;
    private Vector3 tossStart;
    private float time;
    private Stage stage;

    public bool ReservesGrip => stage >= Stage.Juice && stage < Stage.Served && stage != Stage.CarryToSink;
    public bool HasReservedWater => stage >= Stage.CarryToSink;

    public PastaFinishing(RecipeCard recipe, Transform lemon, Transform grater, Transform pot, Transform water, Transform noodles, PotFilling filling)
    {
        this.recipe = recipe;
        this.lemon = lemon;
        this.grater = grater;
        graterRest = grater.position;
        graterRotation = grater.rotation;
        this.pot = pot;
        this.water = water;
        this.noodles = noodles;
        this.filling = filling;
        Transform faucet = filling.FaucetOutlet;
        cup = lemon.parent.Find("Measuring Cup");
        oil = lemon.parent.Find("Olive Oil Bottle");
        parmesan = lemon.parent.Find("Parmesan");
        pepper = lemon.parent.Find("Pepper Grinder");
        lemonRest = lemon.position;
        cupRest = cup.position;
        oilRest = oil.position;
        parmesanRest = parmesan.position;
        pepperRest = pepper.position;
        potRotation = pot.rotation;
        station = new GameObject("Pasta preparation and serving dishes");
        station.transform.SetParent(lemon.parent.parent, false);

        Material ceramic = Surface(new Color32(225, 218, 247, 255));
        Material yellow = Surface(new Color32(248, 191, 51, 255));
        Material pulp = Surface(new Color32(255, 223, 109, 255));
        var starchyWater = Surface(new Color32(210, 191, 143, 255));
        liquidMaterial = Surface(Color.white);
        Material hint = Surface(new Color32(72, 165, 239, 255));

        bowlRest = new Vector3(0.235f, 0.905f, 0.24f);
        bowl = Dish("Pasta bowl", bowlRest, 0.125f, 0.065f, ceramic);
        bowl.gameObject.SetActive(false);
        juiceBowl = Dish("Lemon juice bowl", new Vector3(-0.28f, 0.905f, 0.37f), 0.052f, 0.028f, ceramic);
        colanderRest = new Vector3(faucet.position.x, 0.88f, faucet.position.z - 0.15f);
        Material steel = Surface(new Color32(173, 192, 197, 255));
        colander = Dish("Colander", colanderRest, 0.108f, 0.055f, steel);
        for (int side = -1; side <= 1; side += 2)
        {
            Piece("Colander grip", PrimitiveType.Cube, colander, new Vector3(side * 0.115f, 0.051f, 0f),
                new Vector3(0.045f, 0.009f, 0.037f), steel);
        }
        Material holes = Surface(new Color32(91, 111, 118, 255));
        for (int i = 0; i < 20; i++)
        {
            float angle = i * 2.39996f;
            float r = 0.047f * Mathf.Sqrt(i / 20f);
            Piece("Drain opening", PrimitiveType.Cylinder, colander,
                new Vector3(r * Mathf.Cos(angle), 0.012f, r * Mathf.Sin(angle)),
                new Vector3(0.0038f, 0.0005f, 0.0038f), holes);
        }
        colander.gameObject.SetActive(false);
        juice = Piece("Lemon juice", PrimitiveType.Cylinder, juiceBowl, new Vector3(0f, 0.012f, 0f),
            new Vector3(0.063f, 0.003f, 0.063f), pulp);
        juice.gameObject.SetActive(false);
        reservedWater = Piece("Reserved pasta water", PrimitiveType.Cylinder, cup, new Vector3(0f, 0.020f, 0f),
            new Vector3(0.055f, 0.003f, 0.055f), starchyWater);
        reservedWater.gameObject.SetActive(false);
        leftHalf = LemonHalf("First lemon half", yellow, pulp);
        rightHalf = LemonHalf("Second lemon half", yellow, pulp);
        leftHalf.gameObject.SetActive(false);
        rightHalf.gameObject.SetActive(false);
        knife = new GameObject("Kitchen knife").transform;
        knife.SetParent(station.transform, false);
        Piece("Knife blade", PrimitiveType.Cube, knife, new Vector3(0f, 0.012f, 0.033f),
            new Vector3(0.004f, 0.025f, 0.089f), Surface(new Color32(174, 188, 201, 255)));
        Piece("Knife handle", PrimitiveType.Cube, knife, new Vector3(0f, 0.018f, -0.038f),
            new Vector3(0.014f, 0.020f, 0.057f), Surface(new Color32(51, 49, 59, 255)));
        knife.position = new Vector3(-0.39f, 0.913f, 0.29f);

        tongs = new GameObject("Kitchen tongs").transform;
        tongs.SetParent(station.transform, false);
        tongs.position = tongsRest;
        Piece("Tong hinge", PrimitiveType.Sphere, tongs, Vector3.zero, new Vector3(0.026f, 0.02f, 0.025f), steel);
        for (int i = 0; i < tongArms.Length; i++)
        {
            Transform arm = new GameObject("Tong arm").transform;
            arm.SetParent(tongs, false);
            tongArms[i] = arm;
            float side = i == 0 ? -1f : 1f;
            arm.localPosition = Vector3.right * (side * 0.008f);
            Piece("Steel arm", PrimitiveType.Cube, arm, Vector3.forward * 0.067f,
                new Vector3(0.010f, 0.006f, 0.135f), steel);
            Piece("Tong tip", PrimitiveType.Sphere, arm, Vector3.forward * 0.137f,
                new Vector3(0.017f, 0.009f, 0.040f), steel);
        }
        PoseTongs(tongsRest, Quaternion.Euler(0f, -28f, 0f), 7f);
        tongs.gameObject.SetActive(false);
        foreach (Transform strand in noodles)
        {
            var line = strand.GetComponent<LineRenderer>();
            if (noodleGlaze == null)
                noodleGlaze = line.sharedMaterial;
            if (liftedStrands.Count < 4)
                liftedStrands.Add(strand);
        }

        zest = Topping("Lemon zest", yellow, 18, 0.006f);
        garnish = Topping("Parmesan", Surface(new Color32(246, 227, 185, 255)), 26, 0.009f);
        groundPepper = Topping("Black pepper", Surface(new Color32(64, 47, 48, 255)), 21, 0.003f);
        stream = Line("Pouring stream", liquidMaterial, 0.008f);
        cupHalo = Ring("Measuring cup highlight", cupRest, 0.058f, hint);
        colanderHalo = Ring("Colander highlight", colanderRest + Vector3.up * 0.045f, 0.116f, hint);
    }

    public void SetOutServingBowl()
    {
        bowl.gameObject.SetActive(true);
        tongs.gameObject.SetActive(true);
    }

    public void Update(bool zested, bool pastaReady)
    {
        bool gripHeld = filling.IsGripHeld;
        bool pressed = gripHeld && !gripWasHeld;
        bool released = !gripHeld && gripWasHeld;
        gripWasHeld = gripHeld;
        time += Time.unscaledDeltaTime;
        stream.enabled = false;
        cupHalo.enabled = stage == Stage.SaveWater && !pressed;
        colanderHalo.enabled = false;
        switch (stage)
        {
            case Stage.WaitingForZest:
                if (zested)
                    Enter(Stage.Juice);
                break;
            case Stage.Juice:
                JuiceLemon();
                break;
            case Stage.WaitingForPasta:
                if (pastaReady)
                {
                    recipe.ShowCookingStep(5);
                    Enter(Stage.SaveWater);
                }
                break;
            case Stage.SaveWater:
                Tip(cup, "Save pasta water", "Scoop out a little cooking water before draining.", cue: KikoCue.LookHere);
                if (pressed)
                {
                    potStart = pot.position;
                    Enter(Stage.Scoop);
                }
                break;
            case Stage.Scoop:
                ScoopPastaWater();
                break;
            case Stage.CarryToSink:
                CarryPotToSink();
                break;
            case Stage.Drain:
                DrainPasta();
                break;
            case Stage.Dress:
                DressPasta();
                break;
            case Stage.ShowToss:
                ShowToss();
                break;
            case Stage.Toss:
                GuideToss(pressed, released);
                break;
            case Stage.TossFeedback:
                TechniqueTip(bowlRest, "Check the coating", "Look for a light, even coating on the strands.",
                    Mathf.Clamp01((2.35f - time) / HopDuration), cue: KikoCue.Unsure);
                if (time >= 2.35f)
                {
                    recipe.ShowCookingStep(7);
                    Enter(Stage.Finish);
                }
                break;
            case Stage.Finish:
                FinishPasta();
                break;
        }
    }

    private void JuiceLemon()
    {
        Tip(juiceBowl, "Juice the lemon", "Cut the lemon in half. Squeeze both halves into a bowl and pick out any seeds.",
            Mathf.Clamp01(time / 0.55f), KikoCue.Careful);
        const float locateKnife = 0.65f;
        if (time < locateKnife)
        {
            recipe.HighlightTool(knife);
            return;
        }

        float juicing = time - locateKnife;
        Vector3 knifeRest = new Vector3(-0.39f, 0.913f, 0.29f);
        Vector3 cut = lemonRest + new Vector3(0f, 0.033f, 0.022f);
        knife.position = juicing < 0.75f ? Arc(knifeRest, cut, Ease(juicing, 0f, 0.75f), 0.09f)
            : Arc(cut, knifeRest, Ease(juicing, 0.9f, 0.65f), 0.07f);
        if (juicing >= 0.8f)
        {
            lemon.gameObject.SetActive(false);
            leftHalf.gameObject.SetActive(true);
            rightHalf.gameObject.SetActive(true);
            Squeeze(leftHalf, -1f, 1.35f, juicing);
            Squeeze(rightHalf, 1f, 2.8f, juicing);
        }
        if (juicing >= 4.35f)
        {
            HideTip();
            Enter(Stage.WaitingForPasta);
        }
    }

    private void Squeeze(Transform half, float side, float start, float juicing)
    {
        Vector3 rest = lemonRest + Vector3.right * (side * 0.038f);
        Vector3 overBowl = juiceBowl.position + Vector3.up * 0.124f;
        float raise = Ease(juicing, start, 0.44f) - Ease(juicing, start + 0.96f, 0.42f);
        half.position = Arc(rest, overBowl, raise, 0.04f);
        half.rotation = Quaternion.Euler(180f * raise, side * 18f, 0f);
        float squeeze = juicing - start;
        if (squeeze >= 0.44f && squeeze <= 0.96f)
        {
            half.localScale = new Vector3(1f, 0.83f + 0.17f * Mathf.Abs(Mathf.Cos(squeeze * 13f)), 1f);
            juice.gameObject.SetActive(true);
            Pour(half.position, juice.position, new Color32(255, 205, 84, 255));
        }
        else
            half.localScale = Vector3.one;
    }

    private void ScoopPastaWater()
    {
        Tip(cup, "Save pasta water", "Scoop out a little cooking water before draining.");
        Vector3 scoop = potStart + new Vector3(0f, 0.11f, -0.035f);
        float dip = Ease(time, 0f, 0.85f) - Ease(time, 1.05f, 0.72f);
        cup.position = Arc(cupRest, scoop, dip, 0.18f);
        cup.rotation = Quaternion.Euler(0f, 0f, -30f * dip);
        if (time >= 0.92f)
            reservedWater.gameObject.SetActive(true);
        if (time < 1.78f)
            return;

        colander.gameObject.SetActive(true);
        filling.SetPotGrabLocked(false);
        Enter(Stage.CarryToSink);
    }

    private void CarryPotToSink()
    {
        bool held = filling.IsHeld;
        Vector3 offset = pot.position - colanderRest;
        bool overColander = new Vector2(offset.x, offset.z).sqrMagnitude <= 0.17f * 0.17f &&
                            offset.y >= -0.045f && offset.y <= 0.55f;

        if (!held && potWasHeld)
        {
            potWasHeld = false;
            filling.SetPotGrabLocked(true);
            if (overColander)
            {
                pourStart = pot.position;
                pourRotation = pot.rotation;
                Enter(Stage.Drain);
                return;
            }

            pot.SetPositionAndRotation(potStart, potRotation);
            needsDrainRetry = true;
            filling.SetPotGrabLocked(false);
        }

        if (held && !potWasHeld)
        {
            time = 0f;
            needsDrainRetry = false;
        }
        potWasHeld = held;
        if (!held)
        {
            recipe.HighlightTool(pot);
            Tip(pot, "Drain the spaghetti", needsDrainRetry
                ? "Is the colander in reach? Bring the pot a little closer to the sink."
                : "Take the pot by its handles and carry it to the colander in the sink.",
                cue: needsDrainRetry ? KikoCue.Unsure : KikoCue.LookHere);
            return;
        }

        colanderHalo.enabled = !overColander;
        TechniqueTip(colanderRest, "Drain the spaghetti", overColander
            ? "Set the pot down by the colander."
            : "Bring the pot over the colander. Keep your face back from the steam.",
            Mathf.Clamp01(time / HopDuration), cue: KikoCue.Careful);
    }

    private void DrainPasta()
    {
        float lean = Ease(time, 0.64f, 0.44f) - Ease(time, 1.70f, 0.38f);
        float hop = 1f - Mathf.Clamp01((time - 3.71f) / HopDuration);
        TechniqueTip(colanderRest, "Drain the spaghetti",
            "Pour slowly into the colander and keep your face back from the steam.", hop,
            lean * 0.48f, -13f * lean, KikoCue.Careful);

        Vector3 sink = colanderRest + new Vector3(0f, 0.22f, -0.10f);
        float align = Ease(time, 0f, 0.64f);
        float returnPot = Ease(time, 2.08f, 0.58f);
        pot.position = Arc(Vector3.Lerp(pourStart, sink, align), potStart, returnPot, 0.13f);
        pot.rotation = Quaternion.Slerp(pourRotation, potRotation, align) * Quaternion.Euler(56f * lean, 0f, 0f);
        if (time >= 0.97f && time < 1.70f)
            Pour(pot.position + new Vector3(0f, 0.065f, 0.12f), colanderRest + Vector3.up * 0.025f,
                new Color32(195, 181, 141, 255));
        if (time >= 1.16f && noodles.parent == pot)
        {
            water.gameObject.SetActive(false);
            PutPastaInto(colander);
        }

        if (time >= 2.68f)
        {
            float transfer = Ease(time, 2.68f, 0.72f) - Ease(time, 3.60f, 0.70f);
            colander.position = Arc(colanderRest, bowlRest + Vector3.up * 0.145f, transfer, 0.12f);
            colander.rotation = Quaternion.Euler(92f * (Ease(time, 3.25f, 0.26f) - Ease(time, 3.59f, 0.25f)), 0f, 0f);
            if (time >= 3.48f && noodles.parent == colander)
                PutPastaInto(bowl);
        }
        if (time < 4.31f)
            return;

        pot.SetPositionAndRotation(potStart, potRotation);
        recipe.ShowCookingStep(6);
        Enter(Stage.Dress);
    }

    private void PutPastaInto(Transform dish)
    {
        noodles.SetParent(dish, false);
        noodles.localPosition = Vector3.down * 0.064f;
        noodles.localRotation = Quaternion.identity;
    }

    private void DressPasta()
    {
        Tip(bowl, "Dress the spaghetti", "Add 1 tbsp olive oil, the lemon zest and juice, and a splash of pasta water.");
        const float oilStarts = 0.65f;
        const float juiceStarts = 2.77f;
        const float waterStarts = 4.89f;
        if (time < oilStarts)
            recipe.HighlightTool(oil);
        else if (time >= oilStarts + 1.5f && time < juiceStarts)
            recipe.HighlightTool(juiceBowl);
        else if (time >= juiceStarts + 1.5f && time < waterStarts)
            recipe.HighlightTool(cup);

        DressPour(oil, oilRest, oilStarts, new Color32(235, 189, 56, 255));
        Vector3 juiceRest = new Vector3(-0.28f, 0.905f, 0.37f);
        DressPour(juiceBowl, juiceRest, juiceStarts, new Color32(255, 205, 84, 255));
        DressPour(cup, cupRest, waterStarts, new Color32(210, 191, 143, 255));
        if (time >= juiceStarts)
            zest.gameObject.SetActive(true);
        if (time >= juiceStarts + 0.81f)
            juice.gameObject.SetActive(false);
        if (time >= waterStarts + 0.81f)
            reservedWater.gameObject.SetActive(false);
        if (time >= waterStarts + 1.51f)
            Enter(Stage.ShowToss);
    }

    private void DressPour(Transform prop, Vector3 rest, float start, Color color)
    {
        float elapsed = time - start;
        if (elapsed < 0f || elapsed >= 1.5f)
            return;
        float reach = Ease(elapsed, 0f, 0.44f) - Ease(elapsed, 1f, 0.49f);
        float tilt = Ease(elapsed, 0.4f, 0.23f) - Ease(elapsed, 0.86f, 0.27f);
        float lip = prop == oil ? 0.115f : 0.05f;
        prop.SetPositionAndRotation(Arc(rest, bowlRest + new Vector3(0.08f, 0.19f, 0f), reach, 0.055f),
            Quaternion.Euler(0f, 0f, 105f * tilt));
        if (elapsed >= 0.63f && elapsed < 0.86f)
            Pour(prop.TransformPoint(0f, lip, 0f), bowlRest + Vector3.up * 0.064f, color);
    }

    private void ShowToss()
    {
        if (time < 0.63f)
            recipe.HighlightTool(tongs);
        float approach = Ease(time, 0.63f, 0.48f);
        float fold = Mathf.Clamp01((time - 1.14f) / 1.25f);
        TechniqueTip(bowlRest, "Toss the spaghetti", TossTechnique,
            Mathf.Clamp01(time / HopDuration), -0.82f * Mathf.Sin(Mathf.PI * fold));
        if (time < 1.14f)
            ReachWithTongs(approach);
        else
            FoldWithTongs(fold, TongReach);
        if (time >= 3.9f)
            Enter(Stage.Toss);
    }

    private Vector3 TongReach => bowlRest + new Vector3(0.018f, 0.093f, -0.127f);

    private void GuideToss(bool pressed, bool released)
    {
        if (pressed && !tossing)
        {
            reachingWithTongs = true;
            time = 0f;
        }
        if (reachingWithTongs)
        {
            ReachWithTongs(Ease(time, 0f, 0.28f));
            if (released)
            {
                reachingWithTongs = false;
                tossing = true;
                tossStart = tongs.position;
                time = 0f;
            }
        }

        if (!reachingWithTongs && !tossing)
            recipe.HighlightTool(tongs);
        float fold = tossing ? Mathf.Clamp01(time / 1.05f) : 0f;
        TechniqueTip(bowlRest, "Toss the spaghetti",
            "Lift a small bundle with the tongs and fold it over.", 1f,
            -0.82f * Mathf.Sin(Mathf.PI * fold));
        if (!tossing)
            return;

        FoldWithTongs(fold, tossStart, leaveFolded: true);
        if (noodleGlaze != null)
        {
            noodleGlaze.SetColor("_BaseColor", Color.Lerp(new Color32(245, 179, 77, 255),
                new Color32(255, 202, 92, 255), fold));
            noodleGlaze.SetFloat("_Smoothness", Mathf.Lerp(0.22f, 0.65f, fold));
        }
        if (fold >= 1f)
            Enter(Stage.TossFeedback);
    }

    private void ReachWithTongs(float reach)
    {
        PoseTongs(Arc(tongsRest, TongReach, reach, 0.09f),
            Quaternion.Euler(18f * reach, Mathf.Lerp(-28f, 0f, reach), 0f),
            Mathf.Lerp(7f, 12f, reach));
    }

    private void FoldWithTongs(float fraction, Vector3 start, bool leaveFolded = false)
    {
        Vector3 across = TongReach + new Vector3(-0.055f, 0f, 0.05f);
        float liftFraction = Ease(fraction, 0f, 0.67f);
        float back = Ease(fraction, 0.67f, 0.33f);
        Vector3 lifted = Arc(start, across, liftFraction, 0.086f);
        float lift = Mathf.Sin(liftFraction * Mathf.PI);
        float settled = leaveFolded ? Ease(fraction, 0.36f, 0.34f) : 0f;
        PoseTongs(Arc(lifted, tongsRest, back, 0.06f),
            Quaternion.Euler(Mathf.Lerp(18f - 42f * lift, 0f, back),
                Mathf.Lerp(-17f * liftFraction, -28f, back), 16f * lift),
            Mathf.Lerp(2f, 9f, Ease(fraction, 0.50f, 0.2f)));
        for (int i = 0; i < liftedStrands.Count; i++)
        {
            Transform strand = liftedStrands[i];
            strand.localPosition = new Vector3(-0.043f * lift - 0.012f * settled,
                (0.068f - i * 0.008f) * lift + 0.004f * settled, 0.038f * lift + 0.015f * settled);
            strand.localRotation = Quaternion.Euler(0f, 26f * lift + 20f * settled, -30f * lift);
        }
    }

    private void PoseTongs(Vector3 position, Quaternion rotation, float opening)
    {
        tongs.SetPositionAndRotation(position, rotation);
        tongArms[0].localRotation = Quaternion.Euler(0f, -opening, 0f);
        tongArms[1].localRotation = Quaternion.Euler(0f, opening, 0f);
    }

    private void FinishPasta()
    {
        if (time < 0.42f)
            recipe.HighlightTool(grater);
        else if (time >= 2.89f && time < 3.56f)
            recipe.HighlightTool(pepper);
        const float strokeStart = 0.9f;
        const float strokeTime = 0.95f;
        float strokeClock = Mathf.Max(0f, time - strokeStart);
        float cycle = Mathf.Repeat(strokeClock, strokeTime);
        float stroke = strokeClock < 2f * strokeTime
            ? Ease(cycle, 0f, 0.42f) - Ease(cycle, 0.50f, 0.45f)
            : 0f;
        float hop = Mathf.Clamp01(time / HopDuration) - Mathf.Clamp01((time - 4.3f) / HopDuration);
        TechniqueTip(bowlRest, "Grate the Parmesan",
            "Steady the grater. Slide the Parmesan down the fine holes with light pressure. " +
            "Stop before your fingers get close to the grater.", hop, stroke, -6f * stroke, KikoCue.Careful);

        float cheese = Ease(time, 0.42f, 0.48f) - Ease(time, 2.89f, 0.57f);
        grater.SetPositionAndRotation(Arc(graterRest, bowlRest + new Vector3(0f, 0.13f, 0f), cheese, 0.05f),
            graterRotation * Quaternion.Euler(-20f * cheese, 0f, 0f));
        float resetLift = strokeClock < 2f * strokeTime ? 0.018f * Mathf.Sin(Ease(cycle, 0.50f, 0.45f) * Mathf.PI) : 0f;
        Vector3 cheeseContact = grater.TransformPoint(0f, 0.033f + resetLift, Mathf.Lerp(0.049f, -0.03f, stroke));
        parmesan.position = Arc(parmesanRest, cheeseContact, cheese, 0.05f);

        float grind = Ease(time, 3.56f, 0.48f) - Ease(time, 4.32f, 0.54f);
        pepper.SetPositionAndRotation(Arc(pepperRest, bowlRest + new Vector3(0.03f, 0.19f, 0f), grind, 0.05f),
            Quaternion.Euler(0f, 45f * Mathf.Sin(time * 18f) * grind, 0f));
        if (time >= 1.26f)
            garnish.gameObject.SetActive(true);
        for (int i = 0; i < garnish.childCount; i++)
        {
            float landed = Ease(time, 1.26f + (i >= garnish.childCount / 2 ? strokeTime : 0f), 0.37f);
            Transform flake = garnish.GetChild(i);
            Vector3 at = flake.localPosition;
            at.y = 0.052f + 0.006f * Mathf.Sin(i * 5f) + 0.075f * (1f - landed);
            flake.localPosition = at;
            flake.gameObject.SetActive(landed > 0f);
        }
        groundPepper.gameObject.SetActive(time >= 3.92f);
        groundPepper.localPosition = Vector3.up * (0.09f * (1f - Ease(time, 3.92f, 0.31f)));
        if (time < 4.94f)
            return;

        HideTip();
        recipe.ShowServed();
        Enter(Stage.Served);
    }

    private void TechniqueTip(Vector3 anchor, string title, string detail, float hop, float stroke = 0f, float tilt = 0f, KikoCue cue = KikoCue.Tip)
    {
        recipe.ShowPrepTip(station.transform, anchor - station.transform.position + Vector3.up * 0.305f,
            title, detail, hop, stroke, hop >= 0.99f, tilt, cue);
    }

    private void Tip(Transform anchor, string title, string detail, float hop = -1f, KikoCue cue = KikoCue.Tip) =>
        recipe.ShowPrepTip(anchor, new Vector3(0f, 0.27f, 0f), title, detail, hop, cue: cue);

    private void HideTip() => recipe.ShowPrepTip(null, Vector3.zero, "", "");

    private void Enter(Stage next)
    {
        stage = next;
        time = 0f;
    }

    private static float Ease(float clock, float start, float duration) =>
        Mathf.SmoothStep(0f, 1f, (clock - start) / duration);

    private static Vector3 Arc(Vector3 from, Vector3 to, float t, float height) =>
        Vector3.Lerp(from, to, t) + Vector3.up * (height * Mathf.Sin(t * Mathf.PI));

    private void Pour(Vector3 from, Vector3 to, Color tint)
    {
        liquidMaterial.SetColor("_BaseColor", tint);
        stream.enabled = true;
        stream.positionCount = 6;
        for (int i = 0; i < stream.positionCount; i++)
        {
            float t = i / (stream.positionCount - 1f);
            Vector3 p = Vector3.Lerp(from, to, t);
            p.y += (from.y - to.y) * 0.26f * t * (1f - t);
            stream.SetPosition(i, p);
        }
    }

    private Material Surface(Color color)
    {
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", color);
        resources.Add(material);
        return material;
    }

    private LineRenderer Line(string label, Material material, float width)
    {
        var line = new GameObject(label, typeof(LineRenderer)).GetComponent<LineRenderer>();
        line.transform.SetParent(station.transform, false);
        line.sharedMaterial = material;
        line.widthMultiplier = width;
        line.enabled = false;
        return line;
    }

    private LineRenderer Ring(string label, Vector3 center, float radius, Material material)
    {
        LineRenderer line = Line(label, material, 0.0045f);
        line.loop = true;
        line.positionCount = 40;
        for (int i = 0; i < line.positionCount; i++)
        {
            float angle = i * 2f * Mathf.PI / line.positionCount;
            line.SetPosition(i, center + new Vector3(radius * Mathf.Cos(angle), 0.008f, radius * Mathf.Sin(angle)));
        }
        return line;
    }

    private Transform Dish(string label, Vector3 position, float radius, float depth, Material material)
    {
        const int segments = 40;
        Vector2[] profile =
        {
            new Vector2(0.001f, 0f), new Vector2(radius * 0.52f, 0f), new Vector2(radius * 0.72f, depth * 0.24f),
            new Vector2(radius, depth), new Vector2(radius - 0.006f, depth), new Vector2(radius * 0.64f, depth * 0.22f),
            new Vector2(0.001f, depth * 0.18f)
        };
        var vertices = new Vector3[profile.Length * segments];
        var faces = new int[(profile.Length - 1) * segments * 6];
        int index = 0;
        for (int ring = 0; ring < profile.Length; ring++)
        {
            for (int i = 0; i < segments; i++)
            {
                float angle = 2f * Mathf.PI * i / segments;
                int a = ring * segments + i;
                int b = ring * segments + (i + 1) % segments;
                vertices[a] = new Vector3(Mathf.Cos(angle) * profile[ring].x, profile[ring].y,
                    Mathf.Sin(angle) * profile[ring].x);
                if (ring == profile.Length - 1)
                    continue;
                faces[index++] = a;
                faces[index++] = a + segments;
                faces[index++] = b;
                faces[index++] = b;
                faces[index++] = a + segments;
                faces[index++] = b + segments;
            }
        }
        var mesh = new Mesh { name = label, vertices = vertices, triangles = faces };
        mesh.RecalculateNormals();
        resources.Add(mesh);
        var dish = new GameObject(label, typeof(MeshFilter), typeof(MeshRenderer));
        dish.transform.SetParent(station.transform, false);
        dish.transform.position = position;
        dish.GetComponent<MeshFilter>().sharedMesh = mesh;
        dish.GetComponent<MeshRenderer>().sharedMaterial = material;
        return dish.transform;
    }

    private Transform LemonHalf(string label, Material peel, Material pulp)
    {
        var half = new GameObject(label).transform;
        half.SetParent(station.transform, false);
        Piece("Lemon rind", PrimitiveType.Sphere, half, new Vector3(0f, -0.009f, 0f),
            new Vector3(0.055f, 0.032f, 0.048f), peel);
        Piece("Cut face", PrimitiveType.Cylinder, half, Vector3.zero, new Vector3(0.050f, 0.002f, 0.044f), pulp);
        return half;
    }

    private Transform Topping(string label, Material material, int count, float size)
    {
        var topping = new GameObject(label).transform;
        topping.SetParent(bowl, false);
        for (int i = 0; i < count; i++)
        {
            float angle = i * 2.39996f;
            float radius = 0.072f * Mathf.Sqrt(i / (float)count);
            Transform flake = Piece(label, PrimitiveType.Cube, topping,
                new Vector3(radius * Mathf.Cos(angle), 0.052f + 0.006f * Mathf.Sin(i * 5f), radius * Mathf.Sin(angle)),
                new Vector3(size, size * 0.24f, size * 0.48f), material);
            flake.localRotation = Quaternion.Euler(0f, i * 43f, i * 27f);
        }
        topping.gameObject.SetActive(false);
        return topping;
    }

    private static Transform Piece(string label, PrimitiveType shape, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject piece = GameObject.CreatePrimitive(shape);
        piece.name = label;
        Collider collider = piece.GetComponent<Collider>();
        collider.enabled = false;
        Object.Destroy(collider);
        piece.transform.SetParent(parent, false);
        piece.transform.localPosition = position;
        piece.transform.localScale = scale;
        piece.GetComponent<Renderer>().sharedMaterial = material;
        return piece.transform;
    }

    public void Dispose()
    {
        if (reservedWater != null)
            Object.Destroy(reservedWater.gameObject);
        Object.Destroy(station);
        foreach (Object resource in resources)
            Object.Destroy(resource);
    }
}
