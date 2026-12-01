using System.Collections.Generic;
using UnityEngine;

namespace Antjam.Level
{
    /// <summary>
    /// Kanat tasarlanan çalışma tezgâhı. Yanına gelince E ile tasarım ekranı açılır.
    /// Aynı zamanda checkpoint: R ile en son ziyaret edilen tezgâha dönülür.
    /// </summary>
    public class Workbench : MonoBehaviour
    {
        public static readonly List<Workbench> All = new List<Workbench>();

        public float interactRadius = 3.2f;
        [Tooltip("Oyuncunun yeniden doğacağı nokta (yoksa tezgâhın önü)")]
        public Transform spawnPoint;
        [Tooltip("Seviyedeki sıra, HUD'da 'Tezgâh 2/3' gibi gösterilir")]
        public int order;
        [Tooltip("Checkpoint alanı: kiwi tezgâhın bu yatay yarıçapı içinde platforma değerse (konmasa, çarpıp düşse bile) checkpoint sayılır (m)")]
        public float checkpointRadius = 12f;
        [Tooltip("Checkpoint alanının tezgâh tabanına göre alt / üst sınırı (m)")]
        public float checkpointBelow = 3f, checkpointAbove = 6f;

        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public Vector3 SpawnPosition => spawnPoint != null ? spawnPoint.position : transform.position + transform.forward * 1.8f + Vector3.up * 0.6f;
        public float SpawnYaw => spawnPoint != null ? spawnPoint.eulerAngles.y : transform.eulerAngles.y + 180f;

        public static Workbench Nearest(Vector3 pos, float maxExtra = 0f)
        {
            Workbench best = null;
            float bestD = float.MaxValue;
            foreach (var w in All)
            {
                float d = Vector3.Distance(pos, w.transform.position);
                if (d < w.interactRadius + maxExtra && d < bestD) { bestD = d; best = w; }
            }
            return best;
        }

        /// <summary>Kiwi bu hub'ın platform alanına girdi mi (konma şartı yok).</summary>
        public bool InCheckpointArea(Vector3 pos)
        {
            Vector3 p = transform.position;
            float dy = pos.y - p.y;
            if (dy < -checkpointBelow || dy > checkpointAbove) return false;
            return new Vector2(pos.x - p.x, pos.z - p.z).sqrMagnitude < checkpointRadius * checkpointRadius;
        }

        /// <summary>Alanında bulunulan en yüksek hub (yoksa null).</summary>
        public static Workbench CheckpointAt(Vector3 pos)
        {
            Workbench best = null;
            foreach (var w in All)
                if (w.InCheckpointArea(pos) && (best == null || w.transform.position.y > best.transform.position.y)) best = w;
            return best;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, interactRadius);
            Gizmos.DrawSphere(SpawnPosition, 0.2f);
            // Checkpoint alanı (yeşil silindir)
            Gizmos.color = new Color(0.3f, 1f, 0.4f, 0.6f);
            Gizmos.matrix = Matrix4x4.TRS(transform.position + Vector3.up * (checkpointAbove - checkpointBelow) * 0.5f, Quaternion.identity,
                                          new Vector3(checkpointRadius * 2f, checkpointAbove + checkpointBelow, checkpointRadius * 2f));
            Gizmos.DrawWireCube(Vector3.zero, Vector3.one);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
