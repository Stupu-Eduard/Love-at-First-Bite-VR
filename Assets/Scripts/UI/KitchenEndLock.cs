using LoveAtFirstBite.Flipping;
using LoveAtFirstBite.Slicing;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Scene reload restores the kitchen. Keep the rig, ray interactors and UI running.
static class KitchenEndLock
{
    public static void Apply(Scene scene)
    {
        var components = Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None);
        foreach (var item in components)
        {
            if (!item || item.gameObject.scene != scene) continue;
            if (item is Burner burner) burner.SetPosition(KnobPosition.Off);
            if (item is Pan pan) pan.StopCooking();
            if (item is SmokeAlarm or SmokeEmitter or PanSizzle or FridgeStockSlot or KnifeSlicer
                or SpatulaCarry or SpatulaFlipController or HotGrabLock or KeyboardFlip
                or LiquidPourer or SeasoningShaker or Meltable or PanHaptics)
                item.enabled = false;
        }

        // Turn off knobs after they have taken the Off pose. Release grabs before
        // making bodies kinematic, since XR restores their old physics on release.
        foreach (var item in components)
        {
            if (!item || item.gameObject.scene != scene) continue;
            if (item is Knob) item.enabled = false;
            if (item is not (Cookable or ServingPlate or Pan or KnifeSlicer or SpatulaCarry
                or SpatulaFlipController or LiquidPourer or SeasoningShaker or Meltable or Knob)) continue;
            var grab = item.GetComponentInParent<XRBaseInteractable>();
            if (grab) grab.enabled = false;
            var body = item.GetComponentInParent<Rigidbody>();
            if (body) body.isKinematic = true;
        }
    }
}
