using System;

using UnityEngine;

public class CameraController : MonoBehaviour {
    private GameObject player;
    private Vector3 velocity = Vector3.zero;
    public float smoothTime = 0.3f;
    [SerializeField] private float diff;
    private bool placed;

    void Awake() {
        player = GameObject.FindGameObjectWithTag("Player");
    }

    void LateUpdate() {
        // The first frame jumps onto the player instead of gliding there from the scene position:
        // after a scene change the player starts next to the stairs, far from where the camera was saved.
        // LateUpdate, because only then every Start has put the player onto its tile.
        if (!placed) {
            placed = true;
            transform.position = new Vector3(player.transform.position.x, player.transform.position.y, transform.position.z);
            return;
        }
        if (NeedToMoveCamera()) {
            Vector3 targetPos = new Vector3(player.transform.position.x, player.transform.position.y, -10);
            transform.position = Vector3.SmoothDamp(transform.position, targetPos, ref velocity, smoothTime);
        }
    }

    private bool NeedToMoveCamera() {
        if (( Math.Abs(transform.position.y - player.transform.position.y) > diff ) || ( Math.Abs(transform.position.x - player.transform.position.x) > diff )) {
            return true;
        }
        return false;
    }
}
