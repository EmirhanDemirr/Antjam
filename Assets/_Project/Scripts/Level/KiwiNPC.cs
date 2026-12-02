using Antjam.Core;
using Antjam.Wind;
using UnityEngine;

namespace Antjam.Level
{
    /// <summary>
    /// Çukurdaki diğer kiwiler. Basit durum makinesi:
    /// Düşüyor (girdap rüzgârında) → Göle düştüyse kıyıya yüzer / yere düştüyse sersemler → Dolaşır, gagalar, oyuncuya bakar.
    /// Kinematik rigidbody: oyuncu çarpabilir ama fizik maliyeti düşük.
    /// </summary>
    public class KiwiNPC : MonoBehaviour
    {
        public enum State { Falling, Swimming, Dazed, Idle, Walking, Alerted, Flying, Dancing }

        public State CurrentState { get; private set; }
        public float SpawnTime { get; private set; }
        public bool IsAirborne => CurrentState == State.Falling || CurrentState == State.Flying;
        public bool IsOnGround => CurrentState == State.Idle || CurrentState == State.Walking || CurrentState == State.Alerted || CurrentState == State.Dazed || CurrentState == State.Dancing;
        public Vector3 Velocity => vel;
        public Vector3 Position => pos;

        Renderer bodyRenderer;
        /// <summary>Herhangi bir kamera (oyun ya da editör) görüyor mu — optimizasyon temizliği için</summary>
        public bool IsVisible
        {
            get
            {
                if (bodyRenderer == null) { var b = transform.Find("Body"); bodyRenderer = b != null ? b.GetComponent<Renderer>() : null; if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<SkinnedMeshRenderer>(); if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<Renderer>(); }
                return bodyRenderer != null && bodyRenderer.isVisible;
            }
        }

        // Uçan kiwi (kendi kanadını yapmış, kaçmaya çalışıyor)
        Wings.WingRig rig;
        float flyAngle, flyRadius, flyTargetRadius, flyClimb, flySpeed, escapeHeight, nextFlap;
        bool talking;
        float danceUntil;

        KiwiColony colony;
        KiwiLook look;
        Rigidbody rb;
        Vector3 pos, vel, home, target;
        // Görsel dönüş: transform'a doğrudan yazılmaz. Interpolasyonlu kinematik gövdede transform yazmak fizik pozunu
        // eski görüntü konumuna geri senkronlayıp MovePosition hedefini iptal edebiliyor (model geride kalıp ışınlanıyordu).
        Quaternion rot = Quaternion.identity;
        float homeRadius, timer, yaw, tumble, peck;
        Vector3 tumbleAxis;
        bool alertPending;
        float alertAt, hopV, groundY;
        Vector3 alertSource;
        const int Mask = ~(1 << 2);

        /// <summary>Yeni bir kiwi indi; dalga 'delay' saniye sonra bu kiwiye ulaşır.</summary>
        public void Alert(Vector3 source, float delay)
        {
            if (CurrentState == State.Falling) return;
            alertPending = true;
            alertSource = source;
            alertAt = Time.time + delay;
        }
        const float BodyRadius = 0.36f;

        public void Init(KiwiColony c, State s, Vector3 position, float wanderRadius)
        {
            colony = c;
            look = GetComponent<KiwiLook>();
            rb = GetComponent<Rigidbody>();
            SpawnTime = Time.time;
            pos = position;
            home = position;
            homeRadius = wanderRadius;
            yaw = Random.Range(0f, 360f);
            tumbleAxis = Random.onUnitSphere;
            transform.position = pos;
            rb.position = pos;
            rot = transform.rotation;
            rb.rotation = rot;
            Enter(s);
            if (s == State.Falling) vel = new Vector3(Random.Range(-2f, 2f), -Random.Range(2f, 8f), Random.Range(-2f, 2f));
        }

        Vector3 fallTarget;
        bool hasFallTarget;

        /// <summary>Düşüşün göldeki iniş noktası (verilmezse düşerken rastgele seçilir).</summary>
        public void SetFallTarget(Vector3 target) { fallTarget = target; hasFallTarget = true; }

        void Enter(State s)
        {
            CurrentState = s;
            if (s != State.Falling) hasFallTarget = false; // bir sonraki düşüşte yeni iniş noktası
            switch (s)
            {
                case State.Dazed: timer = Random.Range(1.5f, 2.8f); break;
                case State.Idle: timer = Random.Range(1.5f, 5f); break;
            }
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (alertPending && Time.time >= alertAt)
            {
                alertPending = false;
                if (!talking && (CurrentState == State.Idle || CurrentState == State.Walking || CurrentState == State.Dazed))
                {
                    groundY = pos.y;
                    hopV = Random.Range(2.2f, 3.4f);
                    timer = Random.Range(0.9f, 1.6f);
                    CurrentState = State.Alerted;
                }
            }
            switch (CurrentState)
            {
                case State.Falling: Fall(dt); break;
                case State.Swimming: Swim(dt); break;
                case State.Dazed: Dazed(dt); break;
                case State.Idle: Idle(dt); break;
                case State.Walking: Walk(dt); break;
                case State.Alerted: Alerted(dt); break;
                case State.Flying: Fly(dt); break;
                case State.Dancing: Dance(dt); break;
            }
            rb.MoveRotation(rot);
            rb.MovePosition(pos);
        }

        // ---------------------------------------------------------------- Uçuş
        /// <summary>Yerdeki kiwi kendi yaptığı kanatlarla havalanır ve girdapta dönerek yükselmeye çalışır.</summary>
        public void StartFlying(Material wingMaterial)
        {
            if (!IsOnGround && CurrentState != State.Swimming) return;
            if (rig == null)
            {
                rig = gameObject.AddComponent<Wings.WingRig>();
                rig.rightPivot = transform.Find("WingPivot_R");
                rig.leftPivot = transform.Find("WingPivot_L");
                rig.wingMaterial = wingMaterial;
            }
            if (rig.rightPivot == null || rig.leftPivot == null) return;
            var designs = new[] { Wings.WingDesign.Default(), Wings.WingDesign.Glider(), Wings.WingDesign.Broad(), Wings.WingDesign.Armored() };
            rig.Build(designs[Random.Range(0, designs.Length)]);
            rig.SetVisible(true);

            Vector3 c = colony.Center;
            Vector3 flat = new Vector3(pos.x - c.x, 0f, pos.z - c.z);
            flyAngle = Mathf.Atan2(flat.z, flat.x);
            flyRadius = flat.magnitude;
            flyTargetRadius = Random.Range(24f, 42f);
            flyClimb = Random.Range(0.8f, 1.8f);
            flySpeed = Random.Range(8f, 11f);
            escapeHeight = Random.Range(150f, 205f);
            vel = Vector3.up * 6f;
            Enter(State.Flying);
        }

        void Fly(float dt)
        {
            Vector3 c = colony.Center;
            flyRadius = Mathf.MoveTowards(flyRadius, flyTargetRadius, 3f * dt);
            flyAngle += flySpeed / Mathf.Max(5f, flyRadius) * dt;
            float h = pos.y + Mathf.Max(flyClimb, vel.y) * dt;
            vel.y = Mathf.MoveTowards(vel.y, flyClimb, 6f * dt);
            Vector3 next = new Vector3(c.x + Mathf.Cos(flyAngle) * flyRadius, h, c.z + Mathf.Sin(flyAngle) * flyRadius);
            Vector3 v = (next - pos) / Mathf.Max(dt, 0.0001f);
            pos = next;
            vel = new Vector3(v.x, vel.y, v.z);

            Vector3 fwd = new Vector3(-Mathf.Sin(flyAngle), 0f, Mathf.Cos(flyAngle));
            rot = Quaternion.LookRotation(fwd) * Quaternion.Euler(-6f, 0f, 24f); // içe yatış
            if (look != null) { look.flying = 1f; look.run = 0f; }
            if (rig != null)
            {
                if (Time.time >= nextFlap) { rig.TriggerFlap(); nextFlap = Time.time + Random.Range(1.2f, 2.5f); }
                rig.UpdatePose(0f, 0.3f, dt);
            }

            // Girdap kimseyi bırakmaz: tepeye yaklaşan geri emilir
            if (pos.y > escapeHeight) KnockDown(new Vector3(-Mathf.Cos(flyAngle), -1.5f, -Mathf.Sin(flyAngle)) * 8f);
        }

        /// <summary>Uçarken çarpışma ya da girdap: kanat kırılır, düşmeye başlar.</summary>
        void KnockDown(Vector3 velocity)
        {
            if (rig != null) rig.SetBroken(true);
            vel = velocity;
            tumbleAxis = Random.onUnitSphere;
            Enter(State.Falling);
        }

        /// <summary>Çarpışma: havadaysa savrulur (kanatlı ise kanat kırılır), yerdeyse sersemler.</summary>
        public void Bonk(Vector3 newVelocity)
        {
            if (CurrentState == State.Flying) KnockDown(newVelocity);
            else if (CurrentState == State.Falling) { vel = newVelocity; tumbleAxis = Random.onUnitSphere; }
            else if (IsOnGround)
            {
                groundY = pos.y;
                Enter(State.Dazed);
            }
        }

        // ---------------------------------------------------------------- Dans (rastgele olay)
        public void StartDance(float seconds)
        {
            if (!IsOnGround || talking) return;
            groundY = pos.y;
            danceUntil = Time.time + seconds + Random.Range(-0.5f, 0.5f);
            Enter(State.Dancing);
        }

        void Dance(float dt)
        {
            // Ritimle zıpla, dön
            float beat = Time.time * 2.4f;
            float hop = Mathf.Abs(Mathf.Sin(beat * Mathf.PI)) * 0.45f;
            pos.y = groundY + hop;
            yaw += 180f * dt;
            rot = Quaternion.Euler(Mathf.Sin(beat * Mathf.PI * 2f) * 15f, yaw, Mathf.Sin(beat * Mathf.PI) * 12f);
            if (look != null) { look.flying = 0.3f; look.run = 1f; look.runCadence = 15f; }
            if (Time.time >= danceUntil) { pos.y = groundY; Enter(State.Idle); }
        }

        /// <summary>Takas penceresi açıkken yerinde durur ve oyuncuya bakar.</summary>
        public void SetTalking(bool t)
        {
            talking = t;
            if (t && IsOnGround) { if (CurrentState == State.Dancing || CurrentState == State.Alerted) pos.y = groundY; Enter(State.Idle); }
        }

        // ---------------------------------------------------------------- Düşüş
        void Fall(float dt)
        {
            // Girdabın gözü kiwiyi göle çeker: yatayda kendi iniş noktasına yönel, dikeyde rüzgâr + yerçekimi
            // (Emir) eskiden hepsi gölün tam ortasına çekiliyordu; artık her kiwinin göl içinde kendi hedefi var
            if (!hasFallTarget) { fallTarget = colony.RandomLakeLanding(); hasFallTarget = true; }
            Vector3 wind = WindField.SampleGlobal(pos);
            Vector3 toCenter = fallTarget - pos;
            Vector3 pull = new Vector3(toCenter.x, 0f, toCenter.z) * 1.5f;
            Vector3 airTarget = new Vector3(pull.x, wind.y, pull.z);
            vel += (Physics.gravity + (airTarget - vel) * 0.4f) * dt; // ~24 m/s limit hız
            // Yatay sapmayı sönümle: savrulma görünsün ama hedefi kaçırmasın
            vel.x = Mathf.Lerp(vel.x, pull.x, dt * 2f);
            vel.z = Mathf.Lerp(vel.z, pull.z, dt * 2f);
            Vector3 step = vel * dt;

            if (Lake.IsInWater(pos + step))
            {
                pos = new Vector3(pos.x + step.x, Lake.SurfaceY - 0.05f, pos.z + step.z);
                vel = Vector3.zero;
                if (rig != null) rig.SetVisible(false); // kırık kanat göle gömüldü
                Enter(State.Swimming);
                colony.OnLanded(this, new Vector3(pos.x, Lake.SurfaceY, pos.z), true);
                return;
            }
            if (Physics.SphereCast(pos, BodyRadius * 0.8f, step.normalized, out RaycastHit hit, step.magnitude + 0.05f, Mask, QueryTriggerInteraction.Ignore))
            {
                if (hit.normal.y > 0.55f)
                {
                    pos = hit.point + Vector3.up * BodyRadius;
                    home = pos;
                    homeRadius = pos.y < 4f ? 10f : 1.5f; // tabandaysa geniş, çıkıntıdaysa dar alanda dolaşır
                    vel = Vector3.zero;
                    if (rig != null) rig.SetVisible(false);
                    Enter(State.Dazed);
                    colony.OnLanded(this, hit.point, false);
                    return;
                }
                // Duvara/kayaya çarptı: sek
                vel = Vector3.Reflect(vel, hit.normal) * 0.35f;
                step = vel * dt;
            }
            pos += step;
            tumble += dt * 420f;
            rot = Quaternion.AngleAxis(tumble, tumbleAxis);
            if (look != null) { look.flying = 1f; look.run = 1f; look.runCadence = 26f; } // çaresizce çırpınır
        }

        // ---------------------------------------------------------------- Yüzme
        void Swim(float dt)
        {
            Vector3 c = colony.Center;
            Vector3 flat = new Vector3(pos.x - c.x, 0, pos.z - c.z);
            float r = flat.magnitude;
            Vector3 outward = r > 0.01f ? flat / r : Vector3.forward;
            // Kıyıya doğru, hafif kavisli
            Vector3 dir = (outward + Vector3.Cross(Vector3.up, outward) * 0.3f).normalized;
            pos += dir * 1.8f * dt;
            pos.y = Lake.SurfaceY - 0.08f + Mathf.Sin(Time.time * 3f + SpawnTime) * 0.03f;
            Face(dir, dt);
            rot = Quaternion.Euler(0, yaw, Mathf.Sin(Time.time * 2f + SpawnTime) * 6f);
            if (look != null) { look.flying = 0f; look.run = 0.5f; look.runCadence = 9f; }

            if (!Lake.IsInWater(pos + Vector3.down * 0.2f) || r > colony.LakeRadius + 1f)
            {
                if (GroundAt(pos, out float gy)) pos.y = gy;
                home = pos;
                homeRadius = 10f;
                Enter(State.Idle);
            }
        }

        // ---------------------------------------------------------------- Yerde
        void Dazed(float dt)
        {
            timer -= dt;
            float wobble = Mathf.Sin(Time.time * 12f) * 18f * Mathf.Clamp01(timer);
            yaw += 220f * dt * Mathf.Clamp01(timer);
            rot = Quaternion.Euler(wobble, yaw, wobble * 0.5f);
            if (look != null) { look.flying = Mathf.MoveTowards(look.flying, 0f, dt * 3f); look.run = 0f; }
            if (timer <= 0f) Enter(State.Idle);
        }

        void Idle(float dt)
        {
            timer -= dt;
            if (look != null) { look.flying = 0f; look.run = 0f; }

            // Oyuncu yakınsa ona dön, yoksa ara sıra gagala
            float pitch = 0f;
            var player = colony.Player;
            if (player != null && (player.position - pos).sqrMagnitude < 16f)
            {
                Face(player.position - pos, dt);
                pitch = -8f; // başını kaldırıp bakar
            }
            else
            {
                peck += dt * 6f;
                pitch = Mathf.Max(0f, Mathf.Sin(peck)) * 35f; // gagalama
            }
            rot = Quaternion.Euler(pitch, yaw, 0f);

            if (talking) { timer = 1f; return; }
            if (timer <= 0f && PickTarget()) Enter(State.Walking);
            else if (timer <= 0f) timer = Random.Range(1f, 3f);
        }

        void Walk(float dt)
        {
            Vector3 to = target - pos;
            to.y = 0f;
            float d = to.magnitude;
            if (d < 0.3f) { Enter(State.Idle); return; }

            Vector3 dir = to / d;
            Face(dir, dt);
            Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            Vector3 next = pos + fwd * Mathf.Min(1.4f * dt, d);
            if (GroundAt(next, out float gy) && Mathf.Abs(gy - pos.y) < 0.6f && !Lake.IsInWater(new Vector3(next.x, gy - 0.3f, next.z)))
            {
                next.y = gy;
                pos = next;
            }
            else { Enter(State.Idle); return; } // kenar, uçurum ya da su: dur

            rot = Quaternion.Euler(0f, yaw, Mathf.Sin(Time.time * 14f) * 4f);
            if (look != null) { look.flying = 0f; look.run = 0.45f; look.runCadence = 12f; }
        }

        /// <summary>Dalga ulaştı: zıpla, sesin geldiği yöne dön; bazıları yeni geleni karşılamaya gider.</summary>
        void Alerted(float dt)
        {
            hopV += Physics.gravity.y * dt;
            pos.y += hopV * dt;
            if (pos.y <= groundY) { pos.y = groundY; hopV = 0f; }

            Face(alertSource - pos, dt * 2f);
            rot = Quaternion.Euler(-12f, yaw, 0f); // başını kaldırıp bakar
            if (look != null) { look.flying = 0f; look.run = hopV > 0f ? 0.6f : 0f; look.runCadence = 18f; }

            timer -= dt;
            if (timer > 0f || pos.y > groundY) return;

            bool sameLevel = Mathf.Abs(alertSource.y - pos.y) < 2f;
            float dist = Vector3.Distance(alertSource, pos);
            if (sameLevel && dist < 30f && Random.value < 0.4f)
            {
                // Karşılamaya git: yeni gelenin yakınına
                Vector2 c = Random.insideUnitCircle.normalized * Random.Range(1.2f, 2.5f);
                Vector3 p = alertSource + new Vector3(c.x, 0f, c.y);
                if (colony.IsWalkable(p) && GroundAt(p, out float gy))
                {
                    home = new Vector3(p.x, gy, p.z);
                    target = home;
                    Enter(State.Walking);
                    return;
                }
            }
            Enter(State.Idle);
        }

        bool PickTarget()
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2 c = Random.insideUnitCircle * homeRadius;
                Vector3 p = home + new Vector3(c.x, 0, c.y);
                if (!colony.IsWalkable(p)) continue;
                if (!GroundAt(p, out float gy)) continue;
                target = new Vector3(p.x, gy, p.z);
                return true;
            }
            return false;
        }

        void Face(Vector3 dir, float dt)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
            float want = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            yaw = Mathf.MoveTowardsAngle(yaw, want, 240f * dt);
        }

        static bool GroundAt(Vector3 p, out float y)
        {
            if (Physics.Raycast(new Vector3(p.x, p.y + 2f, p.z), Vector3.down, out RaycastHit hit, 5f, Mask, QueryTriggerInteraction.Ignore)
                && hit.normal.y > 0.6f)
            {
                y = hit.point.y + BodyRadius;
                return true;
            }
            y = p.y;
            return false;
        }
    }
}
