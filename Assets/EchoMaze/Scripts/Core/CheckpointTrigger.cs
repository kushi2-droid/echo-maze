using System;
using UnityEngine;

namespace EchoMaze
{
    /// <summary>
    /// Marks a checkpoint room trigger (e.g., Start Room or Puzzle Room).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class CheckpointTrigger : MonoBehaviour
    {
        [SerializeField] private string checkpointLabel = "CHECKPOINT";
        [SerializeField] private float respawnYaw = 0f;
        [SerializeField] private bool isPuzzleCheckpoint = false;

        public bool Activated { get; private set; }
        public string Label => checkpointLabel;
        public Vector3 RespawnPosition => new Vector3(transform.position.x, 0.05f, transform.position.z);
        public float RespawnYaw => respawnYaw;

        private GameSessionManager _session;

        public void Configure(GameSessionManager session, string label, float yaw, bool puzzle)
        {
            _session = session;
            checkpointLabel = label;
            respawnYaw = yaw;
            isPuzzleCheckpoint = puzzle;
            Activated = false;

            Collider col = GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (Activated || !other.CompareTag("Player"))
            {
                return;
            }

            if (_session == null)
            {
                _session = FindAnyObjectByType<GameSessionManager>();
            }

            if (_session != null && _session.Phase == GamePhase.Playing)
            {
                Activated = true;
                _session.ActivateCheckpoint(RespawnPosition, respawnYaw, checkpointLabel, isPuzzleCheckpoint);
            }
        }
    }
}
