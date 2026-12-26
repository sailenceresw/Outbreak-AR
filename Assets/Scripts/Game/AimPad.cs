using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// The part of the screen between the buttons: slide on it to move the crosshair, tap it to shoot there. It sits
// under every other canvas, so buttons, menus and pages get their touches first.
public class AimPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IPointerClickHandler
{
    const int BehindEverything = -50;

    WeaponSystem weapons;
    // the finger that's down, or none
    int? finger;

    public bool Held => finger.HasValue;

    public static AimPad Create(WeaponSystem weapons)
    {
        GameObject holder = new GameObject("AimPad", typeof(RectTransform));
        Canvas canvas = holder.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = BehindEverything;
        holder.AddComponent<GraphicRaycaster>();

        GameObject surface = new GameObject("Surface", typeof(RectTransform));
        RectTransform rect = (RectTransform)surface.transform;
        rect.SetParent(holder.transform, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        // nothing to see; it's only there to be touched
        Image face = surface.AddComponent<Image>();
        face.color = Color.clear;
        face.canvasRenderer.cullTransparentMesh = true;

        AimPad pad = surface.AddComponent<AimPad>();
        pad.weapons = weapons;
        surface.SetActive(false);
        return pad;
    }

    public void SetActive(bool active)
    {
        if (gameObject.activeSelf != active) gameObject.SetActive(active);
    }

    void OnDisable() => finger = null;

    public void OnPointerDown(PointerEventData touch)
    {
        if (finger == null) finger = touch.pointerId;
    }

    public void OnPointerUp(PointerEventData touch)
    {
        if (finger == touch.pointerId) finger = null;
    }

    public void OnDrag(PointerEventData touch)
    {
        if (finger == touch.pointerId) Slide(weapons, touch);
    }

    public void OnPointerClick(PointerEventData touch)
    {
        if (touch.dragging) return;
        weapons.TapShoot(touch.position.x / Screen.width * 2f - 1f, touch.position.y / Screen.height * 2f - 1f);
    }

    public static void Slide(WeaponSystem weapons, PointerEventData touch)
    {
        weapons.SlideAim(touch.delta.x / Screen.width, touch.delta.y / Screen.height);
    }
}
