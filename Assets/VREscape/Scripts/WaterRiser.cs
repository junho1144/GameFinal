using UnityEngine;

namespace VREscape
{
    /// <summary>
    /// 방 안에 차오르는 물. 격자 메시를 움직여 수면이 살짝 철렁이고,
    /// 수도관 물줄기가 떨어지는 곳에서 물결이 퍼짐.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public class WaterRiser : MonoBehaviour
    {
        [Header("Level")]
        public float startHeight = 0.02f;
        [Tooltip("물이 차오르는 최대 높이 (m). 눈높이보다 낮게")]
        public float maxHeight = 1.0f;
        [Tooltip("처음 빠르게 차오르는 시간(초)")]
        public float fastRiseTime = 7f;
        [Tooltip("빠른 단계에서 도달하는 비율 (0.9 = 게임오버 직전)")]
        public float fastRiseFraction = 0.6f;
        [Tooltip("그 다음 끝까지 차는 시간(초). 이 안에 버튼을 못 쏘면 실패")]
        public float finalRiseTime = 25f;
        public float drainSpeed = 0.25f;
        public Renderer waterRenderer;

        [Header("Surface")]
        public float size = 15.7f;
        public int resolution = 40;
        public float uvTile = 3f;

        [Header("Waves (철렁임) — 멀미가 나면 값을 줄이세요")]
        public float waveHeight = 0.025f;
        public float sloshHeight = 0.05f;
        public float sloshSpeed = 0.35f;
        public float rippleHeight = 0.035f;
        public float normalScrollSpeed = 0.03f;

        [Header("Jet impact")]
        public ParticleSystem rippleSource;
        public Transform rippleCenter;
        [Tooltip("배수관이 여러 개일 때: 물줄기와 떨어지는 지점 (같은 순서)")]
        public ParticleSystem[] rippleSources;
        public Transform[] rippleCenters;
        [Tooltip("수면 높이를 따라 올라갈 오브젝트 (물보라 등)")]
        public Transform[] followers;

        enum State { Idle, Rising, Draining }
        State state = State.Idle;

        Mesh mesh;
        Vector3[] baseVerts;
        Vector3[] verts;
        Material matInstance;

        float riseElapsed;

        public bool IsFull => state == State.Rising && riseElapsed >= fastRiseTime + finalRiseTime;
        public bool InFinalStage => state == State.Rising && riseElapsed >= fastRiseTime;
        public float SecondsLeft => Mathf.Max(0f, fastRiseTime + finalRiseTime - riseElapsed);
        public float Progress => Mathf.InverseLerp(startHeight, maxHeight, transform.position.y);

        void Awake() { BuildGrid(); }

        void Start()
        {
            if (!waterRenderer) waterRenderer = GetComponent<Renderer>();
            SetY(startHeight);
            if (waterRenderer)
            {
                matInstance = waterRenderer.material;
                waterRenderer.enabled = false;
            }
        }

        public void StartRising()
        {
            state = State.Rising;
            riseElapsed = 0f;
            if (waterRenderer) waterRenderer.enabled = true;
        }

        public void Drain() { state = State.Draining; }

        void Update()
        {
            float y = transform.position.y;
            if (state == State.Rising)
            {
                riseElapsed += Time.deltaTime;
                float f;
                if (riseElapsed < fastRiseTime)
                {
                    float u = riseElapsed / Mathf.Max(0.01f, fastRiseTime);
                    f = fastRiseFraction * (1f - (1f - u) * (1f - u)); // 빠르게 시작해서 점점 느려짐
                }
                else
                {
                    float u = Mathf.Clamp01((riseElapsed - fastRiseTime) / Mathf.Max(0.01f, finalRiseTime));
                    f = Mathf.Lerp(fastRiseFraction, 1f, u);
                }
                y = Mathf.Lerp(startHeight, maxHeight, f);
            }
            else if (state == State.Draining)
            {
                y = Mathf.MoveTowards(y, startHeight, drainSpeed * Time.deltaTime);
                if (y <= startHeight + 0.0001f)
                {
                    state = State.Idle;
                    if (waterRenderer) waterRenderer.enabled = false;
                }
            }
            SetY(y);

            if (followers != null)
            {
                foreach (var f in followers)
                {
                    if (!f) continue;
                    var p = f.position;
                    p.y = transform.position.y + 0.03f;
                    f.position = p;
                }
            }

            if (waterRenderer && waterRenderer.enabled) AnimateSurface();
        }

        void SetY(float y)
        {
            var p = transform.position;
            p.y = y;
            transform.position = p;
        }

        void BuildGrid()
        {
            int n = Mathf.Max(2, resolution);
            int count = (n + 1) * (n + 1);
            baseVerts = new Vector3[count];
            verts = new Vector3[count];
            var uv = new Vector2[count];
            var normals = new Vector3[count];
            var tangents = new Vector4[count];
            float half = size * 0.5f;

            for (int z = 0, i = 0; z <= n; z++)
            {
                for (int x = 0; x <= n; x++, i++)
                {
                    float bx = -half + size * x / n;
                    float bz = -half + size * z / n;
                    baseVerts[i] = new Vector3(bx, 0f, bz);
                    verts[i] = baseVerts[i];
                    uv[i] = new Vector2(bx / uvTile, bz / uvTile);
                    normals[i] = Vector3.up;
                    tangents[i] = new Vector4(1f, 0f, 0f, -1f);
                }
            }

            var tris = new int[n * n * 6];
            for (int z = 0, t = 0; z < n; z++)
            {
                for (int x = 0; x < n; x++)
                {
                    int a = z * (n + 1) + x;
                    int b = a + n + 1;
                    tris[t++] = a; tris[t++] = b; tris[t++] = a + 1;
                    tris[t++] = a + 1; tris[t++] = b; tris[t++] = b + 1;
                }
            }

            mesh = new Mesh { name = "WaterSurface" };
            mesh.MarkDynamic();
            mesh.vertices = verts;
            mesh.uv = uv;
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.triangles = tris;
            mesh.bounds = new Bounds(Vector3.zero, new Vector3(size, 1f, size));
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        void AnimateSurface()
        {
            float t = Time.time;
            float half = size * 0.5f;
            float sx = sloshHeight * Mathf.Sin(t * sloshSpeed * 2f * Mathf.PI);
            float sz = 0.5f * sloshHeight * Mathf.Cos(t * sloshSpeed * 1.3f * 2f * Mathf.PI);

            bool rip = rippleSource != null && rippleCenter != null && rippleSource.isEmitting;
            Vector3 rc = rip ? transform.InverseTransformPoint(rippleCenter.position) : Vector3.zero;
            if (!rip && rippleSources != null && rippleCenters != null)
            {
                for (int k = 0; k < rippleSources.Length && k < rippleCenters.Length; k++)
                {
                    if (rippleSources[k] != null && rippleCenters[k] != null && rippleSources[k].isEmitting)
                    {
                        rip = true;
                        rc = transform.InverseTransformPoint(rippleCenters[k].position);
                        break;
                    }
                }
            }

            for (int i = 0; i < baseVerts.Length; i++)
            {
                Vector3 b = baseVerts[i];
                float y = waveHeight * (0.6f * Mathf.Sin(b.x * 0.9f + t * 1.3f) + 0.4f * Mathf.Sin(b.z * 1.3f - t * 1.7f + b.x * 0.4f))
                          + sx * (b.x / half) + sz * (b.z / half);
                if (rip)
                {
                    float dx = b.x - rc.x, dz = b.z - rc.z;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    y += rippleHeight * Mathf.Sin(d * 7f - t * 6f) * Mathf.Exp(-d * 0.5f);
                }
                verts[i] = new Vector3(b.x, y, b.z);
            }
            mesh.vertices = verts;
            mesh.RecalculateNormals();

            if (matInstance) matInstance.SetTextureOffset("_BaseMap", new Vector2(t * normalScrollSpeed, t * normalScrollSpeed * 0.7f));
        }
    }
}
