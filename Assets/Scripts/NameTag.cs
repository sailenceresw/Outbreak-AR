using TMPro;
using UnityEngine;

// A name floating over a zombie's head, always turned to the player. Gone when the zombie falls.
public class NameTag : MonoBehaviour
{
    ZombieController zombie;
    Transform eye;

    public static void Attach(ZombieController zombie, string name, float height, TMP_FontAsset font)
    {
        GameObject holder = new GameObject("Name");
        holder.transform.SetParent(zombie.transform, false);
        holder.transform.localPosition = Vector3.up * height;
        TextMeshPro text = holder.AddComponent<TextMeshPro>();
        if (font != null) text.font = font;
        text.text = name.ToUpper();
        // about 14 cm tall letters: readable from across a room
        text.fontSize = 1.6f;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = UIStyle.Gold;
        NameTag tag = holder.AddComponent<NameTag>();
        tag.zombie = zombie;
        tag.eye = Camera.main != null ? Camera.main.transform : null;
    }

    void LateUpdate()
    {
        if (zombie == null || zombie.IsDead)
        {
            Destroy(gameObject);
            return;
        }
        if (eye == null) return;
        Vector3 away = transform.position - eye.position;
        away.y = 0f;
        if (away.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(away);
    }
}
