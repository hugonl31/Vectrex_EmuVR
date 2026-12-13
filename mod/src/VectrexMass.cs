// VectrexStereo - pins the CAD console's mass properties: centre of mass, inertia tensor and its rotation.
// Copyright (c) 2026 Hugo Bokhorst. Licensed under the GNU GPL v3 - see LICENSE.
//
// Unity derives a Rigidbody's centre of mass and inertia from its colliders, so a change to the colliders (such as the cartridge corridor's) shifts
// the console's inertia axes enough to change how it answers a light knock (a 20 g box resting on the rear of the case slid off). The console's
// mass (7 kg) is EmuVR's; the centre of mass, the inertia tensor and its rotation are set here to fixed values measured live in EmuVR, every frame
// they differ, so they hold whatever the colliders are. Only on the CAD console. MassFix.Off = true (a test switch) leaves Unity's own values.
using System.Collections.Generic; using MelonLoader; using UnityEngine;
namespace VectrexStereo {
public static class MassFix {
    public static bool Off;
    // Measured live in EmuVR with a cart seated and an overlay on; with these values the box on the rear of the case stays put. Unpinned, the
    // values wander with the console's history (loading, re-seating the cart, putting an overlay on); they are pinned to its usual state.
    static readonly Vector3 COM = new Vector3(0.000625f, 0.177675f, -0.065783f);
    static readonly Vector3 INERTIA = new Vector3(0.09351022f, 0.05902032f, 0.08791164f);
    static readonly Quaternion ROT = new Quaternion(0.036790f, 0.036853f, -0.036444f, 0.997978f);
    static int logs, applied;
    public static int Applied { get { return applied; } }
    static bool Off_(Rigidbody rb, out string why) {   // a real difference means the pin is gone (Unity recomputed); Unity's own float rounding does not count
        float dc = (rb.centerOfMass - COM).magnitude * 1000f;
        var I = rb.inertiaTensor; float di = Mathf.Max(Mathf.Abs(I.x / INERTIA.x - 1f), Mathf.Max(Mathf.Abs(I.y / INERTIA.y - 1f), Mathf.Abs(I.z / INERTIA.z - 1f))) * 100f;
        float da = Quaternion.Angle(rb.inertiaTensorRotation, ROT);
        why = "centre of mass off " + dc.ToString("F3") + " mm, inertia off " + di.ToString("F3") + " %, rotation off " + da.ToString("F3") + " deg";
        return dc > 0.05f || di > 0.1f || da > 0.05f;
    }
    public static void Apply(List<MonoBehaviour> scs) {
        if (Off) return;
        foreach (var sc in scs) {
            if (sc == null || !Sheet.IsCad(sc.transform)) continue;
            var rb = sc.GetComponentInParent<Rigidbody>(); if (rb == null || rb.isKinematic) continue;   // not while EmuVR holds it kinematic (in a hand)
            string why; if (!Off_(rb, out why)) continue;
            rb.centerOfMass = COM; rb.inertiaTensor = INERTIA; rb.inertiaTensorRotation = ROT; applied++;
            if (logs++ < 20) MelonLogger.Msg("mass: " + sc.gameObject.name + ": v2g's centre of mass and inertia set (#" + applied + "; Unity's own values had " + why + ")");
        }
    }
}
}
