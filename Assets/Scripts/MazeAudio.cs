using UnityEngine;

/// <summary>
/// 程序化压迫音：心跳、追猎者脚步、低频 drone、玩家脚步。
/// 不依赖任何音频素材，全部在运行时用正弦与噪声合成。
/// 距离越近，心跳越急、脚步越清楚；隔墙时脚步会被闷掉。
/// 这一版补上了交互音：拾取、开柜、开门、拉闸、发电机、道具与技能。
/// </summary>
[DisallowMultipleComponent]
public class MazeAudio : MonoBehaviour
{
    const int Rate = 44100;

    public static MazeAudio Instance;

    public MazeGameManager game;

    Transform playerT;
    MazeChaser chaser;

    AudioSource beatSrc;
    AudioSource droneSrc;
    AudioSource stepSrc;
    AudioSource playerStepSrc;
    AudioLowPassFilter stepLp;

    AudioClip thumpClip;
    AudioClip stepClip;
    AudioClip droneClip;
    AudioClip whooshClip;
    AudioClip growlClip;
    AudioClip scrapeClip;
    AudioSource cueSrc;

    // 交互音：世界内定位池 + 玩家反馈池。
    // 池子是为了让同一种声音能叠着响（连捡三样东西时不会互相掐断）。
    AudioSource[] worldPool;
    AudioSource[] uiPool;
    int worldCursor;
    int uiCursor;

    AudioClip pickupClip;
    AudioClip batteryClip;
    AudioClip keyClip;
    AudioClip fuelClip;
    AudioClip cabinetOpenClip;
    AudioClip cabinetCloseClip;
    AudioClip doorOpenClip;
    AudioClip doorCloseClip;
    AudioClip breakerClip;
    AudioClip generatorClip;
    AudioClip itemClip;
    AudioClip denyClip;
    AudioClip powerOnClip;
    AudioClip hazardClip;
    AudioClip flashClip;
    AudioClip skillClip;
    AudioClip trapClip;
    AudioClip winClip;
    AudioClip lockedClip;

    float beatTimer;
    bool lub;
    float stepTimer;
    float playerStepTimer;
    Vector3 lastChaserPos;
    bool lastChaserPosInit;

    /// <summary>交互音的种类。Ui 播 2D，At 在场景里按位置播 3D。</summary>
    public enum Sfx
    {
        Pickup = 0,
        Battery = 1,
        Key = 2,
        Fuel = 3,
        CabinetOpen = 4,
        CabinetClose = 5,
        DoorOpen = 6,
        DoorClose = 7,
        Breaker = 8,
        Generator = 9,
        ItemUse = 10,
        Deny = 11,
        PowerOn = 12,
        Hazard = 13,
        Flash = 14,
        Skill = 15,
        TrapArm = 16,
        Win = 17,
        Locked = 18
    }

    public static void Ui(Sfx kind, float volume = 1f)
    {
        if (Instance != null) Instance.PlayUi(kind, volume);
    }

    public static void At(Sfx kind, Vector3 pos, float volume = 1f)
    {
        if (Instance != null) Instance.PlayAt(kind, pos, volume);
    }

    public static MazeAudio Attach(MazeGameManager g)
    {
        GameObject go = new GameObject("MazeAudio");
        go.transform.SetParent(g.transform, false);
        MazeAudio a = go.AddComponent<MazeAudio>();
        a.game = g;
        return a;
    }

    /// <summary>门被撞/被楔住时的一记闷响（2D，调用方负责距离判断）。</summary>
    public void PlayDoorThump(float volume)
    {
        if (beatSrc == null || thumpClip == null) return;
        beatSrc.PlayOneShot(thumpClip, Mathf.Clamp01(volume));
    }

    /// <summary>追猎者的三种提示音：出刀风、发现玩家的低吼、被打断的刮地。</summary>
    public enum ChaserCue { Whoosh = 0, Growl = 1, Scrape = 2 }

    /// <summary>在世界坐标处播一记追猎者音效（3D，调用方负责时机）。</summary>
    public void PlayChaserCue(Vector3 pos, ChaserCue cue)
    {
        if (cueSrc == null) return;
        AudioClip clip = cue == ChaserCue.Whoosh ? whooshClip
                       : cue == ChaserCue.Growl ? growlClip : scrapeClip;
        if (clip == null) return;
        cueSrc.transform.position = pos + Vector3.up * 1.2f;
        cueSrc.PlayOneShot(clip, cue == ChaserCue.Whoosh ? 0.5f : 0.75f);
    }

    /// <summary>追猎者提示音的音源是否就绪（测试用）。</summary>
    public bool HasCueSource { get { return cueSrc != null; } }

    /// <summary>提示音是否正在播放（测试用）。</summary>
    public bool CuePlaying { get { return cueSrc != null && cueSrc.isPlaying; } }

    public void Bind(Transform player, MazeChaser ch)
    {
        playerT = player;
        chaser = ch;
        if (chaser != null) stepSrc.transform.position = chaser.transform.position + Vector3.up * 0.4f;
    }

    void Awake()
    {
        Instance = this;

        thumpClip = BuildThump();
        stepClip = BuildStep();
        droneClip = BuildDrone();
        whooshClip = BuildWhoosh();
        growlClip = BuildGrowl();
        scrapeClip = BuildScrape();

        pickupClip = BuildPickup();
        batteryClip = BuildBattery();
        keyClip = BuildKey();
        fuelClip = BuildFuel();
        cabinetOpenClip = BuildCabinetOpen();
        cabinetCloseClip = BuildCabinetClose();
        doorOpenClip = BuildDoorOpen();
        doorCloseClip = BuildDoorClose();
        breakerClip = BuildBreaker();
        generatorClip = BuildGenerator();
        itemClip = BuildItemUse();
        denyClip = BuildDeny();
        powerOnClip = BuildPowerOn();
        hazardClip = BuildHazard();
        flashClip = BuildFlash();
        skillClip = BuildSkill();
        trapClip = BuildTrapArm();
        winClip = BuildWin();
        lockedClip = BuildLocked();

        beatSrc = gameObject.AddComponent<AudioSource>();
        beatSrc.playOnAwake = false;
        beatSrc.spatialBlend = 0f;

        droneSrc = gameObject.AddComponent<AudioSource>();
        droneSrc.playOnAwake = false;
        droneSrc.clip = droneClip;
        droneSrc.loop = true;
        droneSrc.spatialBlend = 0f;
        droneSrc.volume = 0f;
        droneSrc.Play();

        GameObject stepGo = new GameObject("ChaserSteps");
        stepGo.transform.SetParent(transform, false);
        stepSrc = stepGo.AddComponent<AudioSource>();
        stepSrc.playOnAwake = false;
        stepSrc.spatialBlend = 1f;
        stepSrc.rolloffMode = AudioRolloffMode.Logarithmic;
        stepSrc.minDistance = 2f;
        stepSrc.maxDistance = 30f;
        stepSrc.dopplerLevel = 0f;
        stepLp = stepGo.AddComponent<AudioLowPassFilter>();
        stepLp.cutoffFrequency = 22000f;

        GameObject pGo = new GameObject("PlayerSteps");
        pGo.transform.SetParent(transform, false);
        playerStepSrc = pGo.AddComponent<AudioSource>();
        playerStepSrc.playOnAwake = false;
        playerStepSrc.spatialBlend = 0f;

        GameObject cGo = new GameObject("ChaserCues");
        cGo.transform.SetParent(transform, false);
        cueSrc = cGo.AddComponent<AudioSource>();
        cueSrc.playOnAwake = false;
        cueSrc.spatialBlend = 1f;
        cueSrc.rolloffMode = AudioRolloffMode.Logarithmic;
        cueSrc.minDistance = 2f;
        cueSrc.maxDistance = 26f;
        cueSrc.dopplerLevel = 0f;

        worldPool = new AudioSource[10];
        for (int i = 0; i < worldPool.Length; i++)
        {
            GameObject go = new GameObject("SfxWorld_" + i);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1.5f;
            src.maxDistance = 24f;
            src.dopplerLevel = 0f;
            worldPool[i] = src;
        }

        uiPool = new AudioSource[6];
        for (int i = 0; i < uiPool.Length; i++)
        {
            GameObject go = new GameObject("SfxUi_" + i);
            go.transform.SetParent(transform, false);
            AudioSource src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            uiPool[i] = src;
        }
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void PlayUi(Sfx kind, float volume)
    {
        if (uiPool == null || uiPool.Length == 0) return;
        AudioClip clip = ClipFor(kind);
        if (clip == null) return;
        AudioSource src = uiPool[uiCursor];
        uiCursor = (uiCursor + 1) % uiPool.Length;
        src.transform.position = playerT != null ? playerT.position : transform.position;
        src.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    void PlayAt(Sfx kind, Vector3 pos, float volume)
    {
        if (worldPool == null || worldPool.Length == 0) return;
        AudioClip clip = ClipFor(kind);
        if (clip == null) return;
        AudioSource src = worldPool[worldCursor];
        worldCursor = (worldCursor + 1) % worldPool.Length;
        src.transform.position = pos;
        src.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    AudioClip ClipFor(Sfx kind)
    {
        switch (kind)
        {
            case Sfx.Pickup: return pickupClip;
            case Sfx.Battery: return batteryClip;
            case Sfx.Key: return keyClip;
            case Sfx.Fuel: return fuelClip;
            case Sfx.CabinetOpen: return cabinetOpenClip;
            case Sfx.CabinetClose: return cabinetCloseClip;
            case Sfx.DoorOpen: return doorOpenClip;
            case Sfx.DoorClose: return doorCloseClip;
            case Sfx.Breaker: return breakerClip;
            case Sfx.Generator: return generatorClip;
            case Sfx.ItemUse: return itemClip;
            case Sfx.Deny: return denyClip;
            case Sfx.PowerOn: return powerOnClip;
            case Sfx.Hazard: return hazardClip;
            case Sfx.Flash: return flashClip;
            case Sfx.Skill: return skillClip;
            case Sfx.TrapArm: return trapClip;
            case Sfx.Win: return winClip;
            case Sfx.Locked: return lockedClip;
            default: return pickupClip;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        bool live = game != null && game.IsPlaying && playerT != null && chaser != null;

        if (!live)
        {
            beatSrc.volume = Mathf.MoveTowards(beatSrc.volume, 0f, dt * 2f);
            droneSrc.volume = Mathf.MoveTowards(droneSrc.volume, 0f, dt * 2f);
            stepSrc.volume = Mathf.MoveTowards(stepSrc.volume, 0f, dt * 3f);
            playerStepSrc.volume = Mathf.MoveTowards(playerStepSrc.volume, 0f, dt * 3f);
            return;
        }

        Vector3 a = playerT.position;
        Vector3 b = chaser.transform.position;
        float dist = Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
        float threat = 1f - Mathf.Clamp01((dist - 5f) / 15f);   // 5m -> 1，20m -> 0
        bool seen = chaser.SeesPlayer;

        beatSrc.volume = Mathf.MoveTowards(beatSrc.volume, 1f, dt * 2f);
        droneSrc.volume = Mathf.MoveTowards(droneSrc.volume, 0.03f + 0.16f * threat, dt * 0.8f);
        stepSrc.volume = Mathf.MoveTowards(stepSrc.volume, 1f, dt * 2f);
        playerStepSrc.volume = Mathf.MoveTowards(playerStepSrc.volume, 1f, dt * 2f);

        // 心跳：距离越近越快；被看见时再提一档。一短一长两拍
        float gap = Mathf.Lerp(1.05f, 0.42f, threat);
        if (seen) gap *= 0.85f;
        beatTimer -= dt;
        if (dist < 21f && beatTimer <= 0f)
        {
            float vol = Mathf.Clamp01(0.55f * threat + (seen ? 0.12f : 0f));
            beatSrc.PlayOneShot(thumpClip, lub ? vol : vol * 0.72f);
            if (lub) { beatTimer = gap * 0.34f; lub = false; }
            else { beatTimer = gap * 0.66f; lub = true; }
        }

        // 追猎者脚步：3D 定位于它脚下，隔墙低通
        stepSrc.transform.position = b + Vector3.up * 0.4f;
        float targetCut = 22000f;
        Vector3 eye = a + Vector3.up * 1.0f;
        Vector3 ear = b + Vector3.up * 1.1f;
        Vector3 to = ear - eye;
        float d3 = to.magnitude;
        if (d3 > 0.2f)
        {
            RaycastHit hit;
            if (Physics.Raycast(eye, to / d3, out hit, d3 - 0.4f, ~0, QueryTriggerInteraction.Ignore))
            {
                Transform h = hit.collider.transform;
                bool self = h == playerT || h.IsChildOf(playerT) || h == chaser.transform || h.IsChildOf(chaser.transform);
                if (!self) targetCut = 700f;
            }
        }
        stepLp.cutoffFrequency = Mathf.Lerp(stepLp.cutoffFrequency, targetCut, dt * 6f);

        // 追猎者脚步：用实际位移算速度，站着不动/原地挥砍时不响
        float chaseSpd = 0f;
        if (lastChaserPosInit)
            chaseSpd = (b - lastChaserPos).magnitude / Mathf.Max(dt, 1e-4f);
        lastChaserPos = b;
        lastChaserPosInit = true;

        if (!chaser.IsStunned && !chaser.IsSnared && chaseSpd > 0.8f)
        {
            float stepGap = Mathf.Clamp(0.46f * (7.5f / chaseSpd), 0.24f, 0.9f);
            stepTimer -= dt;
            if (stepTimer <= 0f)
            {
                stepTimer = stepGap * Random.Range(0.93f, 1.07f);
                float vol = Mathf.Clamp01(1f - dist / 28f);
                if (vol > 0.02f) stepSrc.PlayOneShot(stepClip, 0.75f * vol * Random.Range(0.85f, 1.1f));
            }
        }
        else
        {
            stepTimer = 0f;
        }

        // 玩家自己的脚步：只有真的在走才响；间隔带一点随机，不然像节拍器
        MazePlayerController pc = playerT.GetComponent<MazePlayerController>();
        bool sprint = pc != null && pc.IsSprinting;
        CharacterController cc = playerT.GetComponent<CharacterController>();
        float planar = cc != null ? new Vector2(cc.velocity.x, cc.velocity.z).magnitude : 0f;
        if (planar < 0.5f || (pc != null && pc.IsSilent))
        {
            playerStepTimer = 0f;
        }
        else
        {
            playerStepTimer -= dt;
            if (playerStepTimer <= 0f)
            {
                float baseGap = sprint ? 0.34f : Mathf.Lerp(0.62f, 0.48f, Mathf.Clamp01(planar / 4.5f));
                playerStepTimer = baseGap * Random.Range(0.94f, 1.06f);
                float vol = sprint ? 0.18f : 0.07f;
                playerStepSrc.PlayOneShot(stepClip, vol * Random.Range(0.85f, 1.15f));
            }
        }

        droneSrc.pitch = 1f + 0.04f * threat;
    }

    // =====================================================================
    // 合成
    // =====================================================================
    static AudioClip MakeClip(string name, float[] data)
    {
        AudioClip c = AudioClip.Create(name, data.Length, 1, Rate, false);
        c.SetData(data, 0);
        return c;
    }

    static float Noise(System.Random rnd)
    {
        return (float)(rnd.NextDouble() * 2.0 - 1.0);
    }

    static AudioClip BuildThump()
    {
        int n = Mathf.RoundToInt(Rate * 0.38f);
        float[] data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float f = Mathf.Lerp(72f, 38f, Mathf.Clamp01(t / 0.3f));
            phase += 2f * Mathf.PI * f / Rate;
            float env = Mathf.Exp(-t * 13f) * Mathf.Clamp01(t * 90f);
            data[i] = Mathf.Sin(phase) * env * 0.9f;
        }
        return MakeClip("heartbeat", data);
    }

    static AudioClip BuildStep()
    {
        int n = Rate / 4;
        float[] data = new float[n];
        System.Random rnd = new System.Random(1337);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float noise = Noise(rnd);
            lp += (noise - lp) * 0.09f;
            float env = Mathf.Exp(-t * 18f) * Mathf.Clamp01(t * 200f);
            data[i] = lp * env * 1.9f;
        }
        return MakeClip("step", data);
    }

    static AudioClip BuildDrone()
    {
        int n = Rate * 3;
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float v = Mathf.Sin(2f * Mathf.PI * 40f * t) * 0.5f
                    + Mathf.Sin(2f * Mathf.PI * 42f * t) * 0.3f
                    + Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.18f;
            data[i] = v * 0.35f;
        }
        return MakeClip("drone", data);
    }

    static AudioClip BuildWhoosh()
    {
        int n = Mathf.RoundToInt(Rate * 0.30f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(20261202);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float u = t / 0.30f;
            // 低频扫过的滤波噪声：起手时闷、掠过时亮
            float noise = Noise(rnd);
            float cut = Mathf.Lerp(0.035f, 0.22f, Mathf.Sin(u * Mathf.PI));
            lp += (noise - lp) * cut;
            float env = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
            env *= env;
            data[i] = lp * env * 2.2f;
        }
        return MakeClip("whoosh", data);
    }

    static AudioClip BuildGrowl()
    {
        int n = Mathf.RoundToInt(Rate * 0.90f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(778);
        float lp = 0f;
        float p1 = 0f, p2 = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            // 两条低频正弦拍频，加一点噪声，17Hz 的颤动像喉咙
            p1 += 2f * Mathf.PI * 57f / Rate;
            p2 += 2f * Mathf.PI * 61f / Rate;
            float noise = Noise(rnd);
            lp += (noise - lp) * 0.06f;
            float trem = 0.72f + 0.28f * Mathf.Sin(2f * Mathf.PI * 17f * t);
            float env = Mathf.Clamp01(t * 8f) * Mathf.Clamp01((0.90f - t) * 3f);
            data[i] = (Mathf.Sin(p1) * 0.45f + Mathf.Sin(p2) * 0.30f + lp * 0.9f) * trem * env * 0.8f;
        }
        return MakeClip("growl", data);
    }

    static AudioClip BuildScrape()
    {
        int n = Mathf.RoundToInt(Rate * 0.50f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(451);
        float hp = 0f, prev = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float noise = Noise(rnd);
            hp = noise - prev + 0.92f * hp;
            prev = noise;
            // 26Hz 门控：粗糙的刮擦感
            float gate = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 26f * t);
            float env = Mathf.Clamp01(t * 25f) * Mathf.Clamp01((0.50f - t) * 6f);
            data[i] = hp * gate * env * 0.55f;
        }
        return MakeClip("scrape", data);
    }

    // ---------------- 交互音 ----------------

    static AudioClip BuildPickup()
    {
        int n = Mathf.RoundToInt(Rate * 0.18f);
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float v = 0f;
            if (t < 0.075f)
            {
                float u = t / 0.075f;
                v += Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(760f, 1180f, u) * t) * (1f - u) * 0.8f;
            }
            else
            {
                float u = (t - 0.075f) / 0.105f;
                v += Mathf.Sin(2f * Mathf.PI * 1560f * t) * Mathf.Clamp01(1f - u) * 0.55f;
            }
            float env = Mathf.Clamp01(t * 380f) * Mathf.Clamp01((0.18f - t) * 40f);
            data[i] = v * env * 0.42f;
        }
        return MakeClip("pickup", data);
    }

    static AudioClip BuildBattery()
    {
        int n = Mathf.RoundToInt(Rate * 0.22f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(31415);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float click = Noise(rnd) * Mathf.Exp(-t * 180f) * 0.7f;
            float buzz = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 240f * t)) * 0.22f
                       * Mathf.Clamp01(t * 60f) * Mathf.Clamp01((0.16f - t) * 22f);
            data[i] = (click + buzz) * 0.55f;
        }
        return MakeClip("battery", data);
    }

    static AudioClip BuildKey()
    {
        int n = Mathf.RoundToInt(Rate * 0.55f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(8899);
        for (int onset = 0; onset < 3; onset++)
        {
            float start = onset * 0.075f;
            float amp = 1f - onset * 0.24f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float lt = t - start;
                if (lt < 0f) continue;
                float env = Mathf.Exp(-lt * 18f) * Mathf.Clamp01(lt * 500f);
                float v = Mathf.Sin(2f * Mathf.PI * 2350f * lt) * 0.34f
                        + Mathf.Sin(2f * Mathf.PI * 3170f * lt) * 0.22f
                        + Mathf.Sin(2f * Mathf.PI * 4260f * lt) * 0.12f;
                data[i] += v * env * amp;
            }
        }
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            data[i] += Noise(rnd) * Mathf.Exp(-t * 90f) * 0.18f;
        }
        return MakeClip("key", data);
    }

    static AudioClip BuildFuel()
    {
        int n = Mathf.RoundToInt(Rate * 0.50f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(5150);
        float lp = 0f;
        float p = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float f = 104f + Mathf.Sin(2f * Mathf.PI * 2.4f * t) * 11f;
            p += 2f * Mathf.PI * f / Rate;
            float noise = Noise(rnd);
            lp += (noise - lp) * 0.055f + (noise - lp) * 0.02f * Mathf.Sin(2f * Mathf.PI * 7f * t);
            float env = Mathf.Clamp01(t * 22f) * Mathf.Clamp01((0.50f - t) * 7f);
            data[i] = (Mathf.Sin(p) * 0.36f + lp * 2.1f) * env * 0.6f;
        }
        return MakeClip("fuel", data);
    }

    static AudioClip BuildCabinetOpen()
    {
        return BuildCreak("cabinet_open", 0.62f, 0.030f, 0.16f, 0.55f, false);
    }

    static AudioClip BuildCabinetClose()
    {
        int n = Mathf.RoundToInt(Rate * 0.26f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(6611);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(92f, 52f, Mathf.Clamp01(t / 0.12f)) * t)
                       * Mathf.Exp(-t * 26f) * 0.7f;
            float rattle = Noise(rnd) * Mathf.Exp(-t * 70f) * 0.22f;
            data[i] = (thud + rattle) * Mathf.Clamp01(t * 500f);
        }
        return MakeClip("cabinet_close", data);
    }

    static AudioClip BuildDoorOpen()
    {
        return BuildCreak("door_open", 0.55f, 0.045f, 0.22f, 0.9f, true);
    }

    static AudioClip BuildDoorClose()
    {
        int n = Mathf.RoundToInt(Rate * 0.34f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(7712);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(78f, 44f, Mathf.Clamp01(t / 0.16f)) * t)
                       * Mathf.Exp(-t * 18f) * 0.85f;
            float metal = Mathf.Sin(2f * Mathf.PI * 1180f * t) * Mathf.Exp(-t * 26f) * 0.16f
                        + Mathf.Sin(2f * Mathf.PI * 1730f * t) * Mathf.Exp(-t * 32f) * 0.10f;
            float noise = Noise(rnd) * Mathf.Exp(-t * 120f) * 0.25f;
            data[i] = (thud + metal + noise) * Mathf.Clamp01(t * 420f);
        }
        return MakeClip("door_close", data);
    }

    /// <summary>门/柜的摩擦声：滤波噪声的通过带从低扫到高，金属版再叠一点共振。</summary>
    static AudioClip BuildCreak(string name, float seconds, float cut0, float cut1, float tone, bool metal)
    {
        int n = Mathf.RoundToInt(Rate * seconds);
        float[] data = new float[n];
        System.Random rnd = new System.Random(name.GetHashCode());
        float lp = 0f;
        float p = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float u = t / seconds;
            float noise = Noise(rnd);
            float cut = Mathf.Lerp(cut0, cut1, u);
            lp += (noise - lp) * cut;
            float grit = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * (7f + 9f * u) * t + Mathf.Sin(t * 31f));
            float env = Mathf.Clamp01(t * 18f) * Mathf.Clamp01((seconds - t) * 5f);
            float v = lp * grit * 2.4f;
            if (metal)
            {
                p += 2f * Mathf.PI * Mathf.Lerp(340f, 760f, u) / Rate;
                v += Mathf.Sin(p) * 0.10f * grit;
            }
            data[i] = v * env * tone;
        }
        return MakeClip(name, data);
    }

    static AudioClip BuildBreaker()
    {
        int n = Mathf.RoundToInt(Rate * 0.85f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(4181);
        float sparkEnv = 0f;
        float humP = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            if (rnd.NextDouble() < 0.0026)
                sparkEnv = 0.75f + (float)rnd.NextDouble() * 0.25f;
            sparkEnv *= 0.986f;
            humP += 2f * Mathf.PI * 61f / Rate;
            float hum = Mathf.Sin(humP) * 0.10f;
            float v = Noise(rnd) * sparkEnv * 1.25f + hum;
            data[i] = v * Mathf.Clamp01(t * 40f) * Mathf.Clamp01((0.85f - t) * 3.5f);
        }
        return MakeClip("breaker", data);
    }

    static AudioClip BuildGenerator()
    {
        int n = Mathf.RoundToInt(Rate * 1.45f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(2718);
        float p1 = 0f, p2 = 0f;
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float rpm = Mathf.Lerp(22f, 46f, Mathf.Clamp01(t / 0.55f));
            p1 += 2f * Mathf.PI * rpm / Rate;
            p2 += 2f * Mathf.PI * (rpm * 2f + 3f) / Rate;
            float noise = Noise(rnd);
            lp += (noise - lp) * 0.05f;
            float env = Mathf.Clamp01(t * 2.6f) * Mathf.Clamp01((1.45f - t) * 2.2f);
            float saw = Mathf.Repeat(p1 / (2f * Mathf.PI), 1f) * 2f - 1f;
            data[i] = (saw * 0.30f + Mathf.Sin(p2) * 0.20f + lp * 0.9f) * env * 0.9f;
        }
        return MakeClip("generator", data);
    }

    static AudioClip BuildItemUse()
    {
        int n = Mathf.RoundToInt(Rate * 0.16f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(123);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float click = Noise(rnd) * Mathf.Exp(-t * 140f) * 0.5f;
            float tick = Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 55f) * 0.35f;
            data[i] = (click + tick) * Mathf.Clamp01(t * 700f);
        }
        return MakeClip("item", data);
    }

    static AudioClip BuildDeny()
    {
        int n = Mathf.RoundToInt(Rate * 0.24f);
        float[] data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float f = Mathf.Lerp(196f, 104f, Mathf.Clamp01(t / 0.20f));
            float env = Mathf.Clamp01(t * 90f) * Mathf.Clamp01((0.24f - t) * 26f);
            data[i] = Mathf.Sin(2f * Mathf.PI * f * t) * env * 0.4f;
        }
        return MakeClip("deny", data);
    }

    static AudioClip BuildPowerOn()
    {
        int n = Mathf.RoundToInt(Rate * 1.30f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(1618);
        float p1 = 0f, p2 = 0f;
        float buzz = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            p1 += 2f * Mathf.PI * 50f / Rate;
            p2 += 2f * Mathf.PI * 100f / Rate;
            buzz += ((float)rnd.NextDouble() < 0.004 ? 1f : 0f) * 0.2f;
            buzz *= 0.97f;
            float tube = Mathf.Sin(2f * Mathf.PI * 2400f * t) * 0.018f;
            float env = Mathf.Clamp01(t * 1.8f) * Mathf.Clamp01((1.30f - t) * 1.7f);
            data[i] = (Mathf.Sin(p1) * 0.30f + Mathf.Sin(p2) * 0.14f + buzz + tube) * env * 0.85f;
        }
        return MakeClip("power_on", data);
    }

    static AudioClip BuildHazard()
    {
        int n = Mathf.RoundToInt(Rate * 0.45f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(9091);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(88f, 46f, Mathf.Clamp01(t / 0.2f)) * t)
                       * Mathf.Exp(-t * 14f) * 0.8f;
            float ring = Mathf.Sin(2f * Mathf.PI * 640f * t) * Mathf.Exp(-t * 20f) * 0.18f
                       + Mathf.Sin(2f * Mathf.PI * 970f * t) * Mathf.Exp(-t * 24f) * 0.10f;
            float noise = Noise(rnd) * Mathf.Exp(-t * 55f) * 0.30f;
            data[i] = (thud + ring + noise) * Mathf.Clamp01(t * 600f);
        }
        return MakeClip("hazard", data);
    }

    static AudioClip BuildFlash()
    {
        int n = Mathf.RoundToInt(Rate * 0.40f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(7777);
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float noise = Noise(rnd);
            lp += (noise - lp) * 0.5f;
            float crack = lp * Mathf.Exp(-t * 18f) * 1.1f;
            float zip = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(2400f, 620f, Mathf.Clamp01(t / 0.2f)) * t)
                      * Mathf.Exp(-t * 26f) * 0.35f;
            data[i] = (crack + zip) * Mathf.Clamp01(t * 900f);
        }
        return MakeClip("flash", data);
    }

    static AudioClip BuildSkill()
    {
        int n = Mathf.RoundToInt(Rate * 0.55f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(3333);
        float p = 0f;
        float lp = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float u = t / 0.55f;
            p += 2f * Mathf.PI * Mathf.Lerp(280f, 1150f, u) / Rate;
            float noise = Noise(rnd);
            lp += (noise - lp) * 0.08f;
            float env = Mathf.Clamp01(t * 9f) * Mathf.Clamp01((0.55f - t) * 4f);
            data[i] = (Mathf.Sin(p) * 0.34f + Mathf.Sin(p * 2f) * 0.14f + lp * 0.55f) * env * 0.8f;
        }
        return MakeClip("skill", data);
    }

    static AudioClip BuildTrapArm()
    {
        int n = Mathf.RoundToInt(Rate * 0.42f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(6060);
        for (int onset = 0; onset < 2; onset++)
        {
            float start = onset * 0.13f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float lt = t - start;
                if (lt < 0f) continue;
                float env = Mathf.Exp(-lt * 90f) * Mathf.Clamp01(lt * 900f);
                float v = Mathf.Sin(2f * Mathf.PI * 760f * lt) * 0.30f
                        + Noise(rnd) * 0.35f;
                data[i] += v * env;
            }
        }
        return MakeClip("trap_arm", data);
    }

    static AudioClip BuildWin()
    {
        int n = Mathf.RoundToInt(Rate * 1.70f);
        float[] data = new float[n];
        float[] notes = { 262f, 330f, 392f, 523f };
        for (int k = 0; k < notes.Length; k++)
        {
            float start = k * 0.17f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float lt = t - start;
                if (lt < 0f) continue;
                float env = Mathf.Clamp01(lt * 26f) * Mathf.Exp(-lt * 1.5f);
                float v = Mathf.Sin(2f * Mathf.PI * notes[k] * lt) * 0.22f
                        + Mathf.Sin(2f * Mathf.PI * notes[k] * 2f * lt) * 0.06f;
                data[i] += v * env;
            }
        }
        return MakeClip("win", data);
    }

    static AudioClip BuildLocked()
    {
        int n = Mathf.RoundToInt(Rate * 0.30f);
        float[] data = new float[n];
        System.Random rnd = new System.Random(2020);
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            float thud = Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(120f, 62f, Mathf.Clamp01(t / 0.10f)) * t)
                       * Mathf.Exp(-t * 24f) * 0.62f;
            float rattle = Noise(rnd) * Mathf.Exp(-t * 80f) * 0.24f
                         + Mathf.Sin(2f * Mathf.PI * 1520f * t) * Mathf.Exp(-t * 34f) * 0.12f;
            data[i] = (thud + rattle) * Mathf.Clamp01(t * 600f);
        }
        return MakeClip("locked", data);
    }
}
