using UnityEngine;

// The GADGET button: sets down the chosen gadget in front of the player (a turret, a mine, barbed wire)
// or throws it (the noise decoy). Gadgets are made at the workbench or bought, and kept in the Inventory.
public class GadgetSystem : GameSystem
{
    public static readonly ItemId[] Kinds = { ItemId.Turret, ItemId.Mine, ItemId.Decoy, ItemId.BarbedWire };
    const string SelectedKey = "Gadget_Selected";
    const string GiftKey = "Gadget_Gift";

    // everyone gets a few to try, once
    protected override void OnBind()
    {
        if (PlayerPrefs.HasKey(GiftKey)) return;
        PlayerPrefs.SetInt(GiftKey, 1);
        Inventory.Add(ItemId.Turret, 1);
        Inventory.Add(ItemId.Mine, 2);
        Inventory.Add(ItemId.Decoy, 1);
        Inventory.Add(ItemId.BarbedWire, 1);
    }

    // the chosen gadget; moves on by itself to one the player still has
    public ItemId Selected
    {
        get
        {
            ItemId saved = (ItemId)PlayerPrefs.GetInt(SelectedKey, (int)Kinds[0]);
            if (System.Array.IndexOf(Kinds, saved) < 0) saved = Kinds[0];
            if (Inventory.Count(saved) > 0) return saved;
            foreach (ItemId kind in Kinds) if (Inventory.Count(kind) > 0) return kind;
            return saved;
        }
    }

    public static string ShortName(ItemId id)
    {
        switch (id)
        {
            case ItemId.Turret: return "TURRET";
            case ItemId.Mine: return "MINE";
            case ItemId.Decoy: return "DECOY";
            default: return "WIRE";
        }
    }

    // the small arrow on the button: the next kind, preferring ones the player has
    public void Cycle()
    {
        int start = System.Array.IndexOf(Kinds, Selected);
        bool haveAny = System.Array.Exists(Kinds, k => Inventory.Count(k) > 0);
        for (int step = 1; step <= Kinds.Length; step++)
        {
            ItemId next = Kinds[(start + step) % Kinds.Length];
            if (haveAny && Inventory.Count(next) <= 0) continue;
            PlayerPrefs.SetInt(SelectedKey, (int)next);
            break;
        }
        GameAudio.Play(GameAudio.DryFire, 0.6f, 1.3f);
    }

    public void Deploy()
    {
        if (!Flow.IsPlaying || MainCamera == null) return;
        ItemId id = Selected;
        if (!Inventory.Use(id))
        {
            ShowMessage("No gadgets left. Craft or buy more in SHOP & CRAFT", 1.8f, new Color(1f, 0.6f, 0.1f));
            GameAudio.Play(GameAudio.DryFire, 0.8f);
            return;
        }

        Transform view = MainCamera.transform;
        Vector3 forward = view.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        forward.Normalize();
        Quaternion facing = Quaternion.LookRotation(forward);
        Vector3 floor = FloorUnderPlayer();

        switch (id)
        {
            case ItemId.Turret:
                SentryTurret.Place(floor + forward * 1.1f, facing, Weapons.GunshotClip);
                ShowMessage("Turret up", 1.2f, UIStyle.Gold);
                break;
            case ItemId.Mine:
                ProximityMine.Place(floor + forward * 1.6f, facing);
                ShowMessage("Mine set. Lure them onto it", 1.4f, UIStyle.Gold);
                break;
            case ItemId.Decoy:
                NoiseDecoy.Throw(view.position + forward * 0.3f - Vector3.up * 0.2f, floor + forward * 3.5f);
                ShowMessage("Decoy out. It blows in 7 seconds", 1.6f, UIStyle.Gold);
                break;
            default:
                BarbedWire.Place(floor + forward * 1.8f, facing);
                ShowMessage("Wire down. It slows anything that crosses", 1.6f, UIStyle.Gold);
                break;
        }
        LifetimeStats.Add(Stat.GadgetsUsed);
    }
}
