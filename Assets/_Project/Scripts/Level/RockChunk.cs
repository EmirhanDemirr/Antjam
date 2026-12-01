using UnityEngine;

namespace Antjam.Level
{
    /// <summary>Kırılan kayanın bir parçası: savrulur, sonra küçülerek kaybolur. Çarpışmaz.</summary>
    public class RockChunk : MonoBehaviour
    {
        public float life = 2.2f;
        public float shrinkTime = 0.8f;
        float t;
        Vector3 start;

        void Start() => start = transform.localScale;

        void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01((t - (life - shrinkTime)) / shrinkTime);
            transform.localScale = start * (1f - k * k);
            if (t >= life) Destroy(gameObject);
        }
    }
}
