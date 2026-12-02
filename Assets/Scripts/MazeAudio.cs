using UnityEngine;

/// <summary>
/// 程序化压迫音：心跳、追猎者脚步、低频 drone、玩家脚步。
/// 不依赖任何音频素材，全部在运行时用正弦与噪声合成。
/// 距离越近，心跳越急、脚步越清楚；隔墙时脚步会被闷掉。
/// </summary>
[DisallowMultipleComponent]
public class MazeAudio : MonoBehaviour
{
    const int Rate = 44100;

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

    float beatTimer;
    bool lub;
    float stepTimer;
    float playerStepTimer;
    Vector3 lastChaserPos;
    bool lastChaserPosInit;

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

    public void Bind(Transform player, MazeChaser ch)
    {
        playerT = player;
        chaser = ch;
        if (chaser != null) stepSrc.transform.position = chaser.transform.position + Vector3.up * 0.4f;
    }

    void Awake()
    {
        thumpClip = BuildThump();
        stepClip = BuildStep();
        droneClip = BuildDrone();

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
            float noise = (float)(rnd.NextDouble() * 2.0 - 1.0);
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
}
