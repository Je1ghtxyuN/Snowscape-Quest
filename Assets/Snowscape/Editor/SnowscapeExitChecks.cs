using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Play mode only. Exercise the real rig, scene colliders and player loop, without invoking trigger callbacks.
internal static class SnowscapeExitChecks
{
    private enum Stage { Start, LockedPortal, Approach, LockedGate, Opening, Crossing, Returning, Done }
    private static Stage stage;
    private static CharacterController body;
    private static CastleGate gate;
    private static BoxCollider portal;
    private static Vector3 threshold, forward;
    private static Quaternion left, right;
    private static float sampleAfter, deadline;
    private const float Step = .08f;

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("Castle exit: " + message);
    }

    // Call before the last kill until true. Call again after closing the victory page until true.
    internal static bool Tick()
    {
        var game = GameRoundManager.Instance;
        if (stage != Stage.Start)
            Require(Time.realtimeSinceStartup < deadline, $"timeout during {stage}.");

        switch (stage)
        {
            case Stage.Start:
                Require(game && game.IsFighting && game.enemiesAlive == 1, "expected one remaining enemy.");
                body = Object.FindObjectOfType<PlayerHealth>().GetComponent<CharacterController>();
                gate = Object.FindObjectOfType<CastleGate>();
                var exit = Object.FindObjectOfType<SceneSwitcher>();
                Require(body && body.enabled && body.CompareTag("Player"), "missing player capsule.");
                Require(gate && gate.leftDoor && gate.rightDoor && gate.triggerCollider &&
                    gate.triggerCollider.isTrigger && gate.specificColliderToRemove, "incomplete gate.");
                Require(exit && exit.targetSceneName == "主菜单", "missing return portal.");
                portal = exit.GetComponent<BoxCollider>();
                Require(portal && portal.enabled && portal.isTrigger && portal.size.y > 0f,
                    "portal has no usable trigger depth.");
                deadline = Time.realtimeSinceStartup + 30f;
                EnterPortal();
                sampleAfter = Time.fixedTime + .12f;
                stage = Stage.LockedPortal;
                return false;

            case Stage.LockedPortal:
                Require(game && game.IsFighting, "portal returned before victory.");
                if (Time.fixedTime < sampleAfter) return false;
                var barrier = gate.specificColliderToRemove;
                Require(barrier.enabled && !barrier.isTrigger, "gate has no solid barrier.");
                threshold = barrier.transform.position;
                forward = gate.transform.forward;
                left = gate.leftDoor.localRotation;
                right = gate.rightDoor.localRotation;
                PlaceOnGround(threshold - forward * 2.5f);
                sampleAfter = Time.fixedTime + .12f;
                stage = Stage.Approach;
                return false;

            case Stage.Approach:
                if (Time.fixedTime < sampleAfter) return false;
                var hit = Walk();
                Require(DoorDistance < 0f, $"player crossed the locked gate at {body.bounds.center}.");
                if ((hit & CollisionFlags.Sides) == 0) return false;
                Require(gate.specificColliderToRemove.Raycast(new Ray(body.bounds.center, forward), out _, 1f),
                    $"player stopped short of the gate at {body.bounds.center}.");
                Require(gate.triggerCollider.bounds.Intersects(body.bounds),
                    $"door approach missed the player at {body.bounds.center}.");
                sampleAfter = Time.fixedTime + .12f;
                stage = Stage.LockedGate;
                return false;

            case Stage.LockedGate:
                Require(game && game.IsFighting && gate.specificColliderToRemove.enabled &&
                    Quaternion.Angle(left, gate.leftDoor.localRotation) < .1f &&
                    Quaternion.Angle(right, gate.rightDoor.localRotation) < .1f, "door moved before victory.");
                if (Time.fixedTime < sampleAfter) return false;
                stage = Stage.Opening;
                Debug.Log($"[Snowscape] PASS gate and portal locked during combat, player at {body.bounds.center}.");
                return true;

            case Stage.Opening:
                Require(game && game.isGameComplete, "expected victory before opening.");
                if (SnowMenu.BlocksGameplay) return false;
                Require(Time.timeScale > 0f, "exploration stayed paused.");
                if (gate.specificColliderToRemove.enabled) return false;
                Require(!gate.triggerCollider.enabled &&
                    Quaternion.Angle(left, gate.leftDoor.localRotation) > 90f &&
                    Quaternion.Angle(right, gate.rightDoor.localRotation) > 90f,
                    "barrier removed before both doors opened.");
                sampleAfter = Time.fixedTime + Time.fixedDeltaTime;
                stage = Stage.Crossing;
                return false;

            case Stage.Crossing:
                if (Time.fixedTime < sampleAfter) return false;
                var start = body.bounds.center;
                var flags = Walk();
                if (DoorDistance <= .5f && Vector3.Dot(body.bounds.center - start, forward) < .005f)
                {
                    var axis = Vector3.up * (body.bounds.extents.y - body.radius);
                    foreach (var obstacle in Physics.CapsuleCastAll(start - axis, start + axis, body.radius,
                                 forward, 3.5f, ~0, QueryTriggerInteraction.Ignore))
                        Debug.Log($"[Snowscape] gate path: {obstacle.collider.name} at {obstacle.point} " +
                            $"normal {obstacle.normal}, distance {obstacle.distance}, bounds {obstacle.collider.bounds}");
                    throw new InvalidOperationException($"Castle exit: opened gate blocked the player from {start} " +
                        $"to {body.bounds.center}, flags {flags}, threshold {threshold}, forward {forward}.");
                }
                if (DoorDistance <= .5f) return false;
                stage = Stage.Returning;
                EnterPortal();
                return false;

            case Stage.Returning:
                if (SceneManager.GetActiveScene().name != "主菜单" || !SnowMenu.Get().Ready) return false;
                Require(!game && SnowMenu.Get().Page == SnowMenu.Screen.Home && Time.timeScale == 1f,
                    "portal did not restore the home page and clock.");
                stage = Stage.Done;
                Debug.Log("[Snowscape] PASS stationary victory, open gate traversal and portal return.");
                return true;

            default:
                return true;
        }
    }

    private static float DoorDistance => Vector3.Dot(body.bounds.center - threshold, forward);

    private static CollisionFlags Walk()
    {
        // Match a 4 m/s walk at the scene's 50 Hz physics rate, including the slope beneath the door.
        sampleAfter = Time.fixedTime + Time.fixedDeltaTime;
        var result = body.Move(forward * Step + Vector3.down * .015f);
        Physics.SyncTransforms();
        return result;
    }

    private static void PlaceOnGround(Vector3 point)
    {
        Require(Physics.Raycast(point + Vector3.up * 2f, Vector3.down, out var floor, 5f,
            1 << 6, QueryTriggerInteraction.Ignore), $"missing courtyard floor below {point}.");
        var center = floor.point + Vector3.up * (body.bounds.extents.y + body.skinWidth + .03f);
        body.transform.position += center - body.bounds.center;
        Physics.SyncTransforms();
        body.Move(Vector3.down * .2f);
        Physics.SyncTransforms();
    }

    private static void EnterPortal()
    {
        // The portal's local Y is its normal. Move across its face from the courtyard.
        Vector3 approach = portal.transform.up * 1.5f;
        PlaceOnGround(portal.bounds.center + approach);
        body.Move(-approach);
        Physics.SyncTransforms();
        var axis = body.bounds.center;
        axis.y = Mathf.Clamp(portal.bounds.center.y, body.bounds.min.y + body.radius, body.bounds.max.y - body.radius);
        Require((portal.ClosestPoint(axis) - axis).sqrMagnitude < .04f,
            $"player missed portal at {body.bounds.center}, expected {portal.bounds.center}.");
    }
}
