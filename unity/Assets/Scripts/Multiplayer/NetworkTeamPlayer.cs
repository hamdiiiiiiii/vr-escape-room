using Unity.Netcode;
using Unity.XR.CoreUtils;
using UnityEngine;

// Sits on the network player prefab (one per player). The prefab has three child objects, Head, LeftHand and RightHand,
// each with a NetworkTransform that the owner controls. On the owner's computer this script copies the real head and
// hands onto them every frame; on the other player's computer they simply show where the teammate is.
// The owner does not see their own copy (it would sit inside their own face).
public class NetworkTeamPlayer : NetworkBehaviour
{
    public Transform head;
    public Transform leftHand;
    public Transform rightHand;

    Transform sourceHead, sourceLeft, sourceRight;
    float nextSearch;

    public override void OnNetworkSpawn()
    {
        if (!IsOwner) return;
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        gameObject.name = "My network player";
    }

    void LateUpdate()
    {
        if (!IsSpawned || !IsOwner) return;
        FindSources();
        if (sourceHead == null) return;

        head.SetPositionAndRotation(sourceHead.position, sourceHead.rotation);
        Place(leftHand, sourceLeft, new Vector3(-0.25f, -0.4f, 0.35f));
        Place(rightHand, sourceRight, new Vector3(0.25f, -0.4f, 0.35f));
    }

    // real controller if there is one, otherwise a spot in front of the head (desktop testing)
    void Place(Transform hand, Transform source, Vector3 fallbackOffset)
    {
        if (source != null) hand.SetPositionAndRotation(source.position, source.rotation);
        else hand.SetPositionAndRotation(sourceHead.TransformPoint(fallbackOffset), sourceHead.rotation);
    }

    // The XR rig can appear after this player spawns (scene loading), so keep looking a few times per second.
    void FindSources()
    {
        if (sourceHead != null && sourceLeft != null && sourceRight != null) return;
        if (Time.unscaledTime < nextSearch) return;
        nextSearch = Time.unscaledTime + 0.5f;

        XROrigin origin = FindFirstObjectByType<XROrigin>();
        if (origin != null && origin.Camera != null)
        {
            sourceHead = origin.Camera.transform;
            if (sourceLeft == null) sourceLeft = FindChildContaining(origin.transform, "left controller", "left hand");
            if (sourceRight == null) sourceRight = FindChildContaining(origin.transform, "right controller", "right hand");
        }
        else if (sourceHead == null && Camera.main != null) sourceHead = Camera.main.transform;
    }

    static Transform FindChildContaining(Transform root, params string[] names)
    {
        foreach (string wanted in names)
            foreach (Transform t in root.GetComponentsInChildren<Transform>(false))
                if (t.name.ToLowerInvariant().Contains(wanted)) return t;
        return null;
    }
}
