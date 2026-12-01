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

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.3f, 0.5f);
            Gizmos.DrawWireSphere(transform.position, interactRadius);
            Gizmos.DrawSphere(SpawnPosition, 0.2f);
        }
    }
}
