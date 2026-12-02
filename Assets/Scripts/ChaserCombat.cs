using UnityEngine;

/// <summary>追猎者三招（P2 启用）。</summary>
public enum ChaserAttackKind
{
    Slash,
    Lunge,
    Sweep
}

/// <summary>单招的数据定义。命中判定统一走 ChaserCombat.Resolve。</summary>
[System.Serializable]
public struct ChaserAttackProfile
{
    public ChaserAttackKind kind;
    /// <summary>水平可达距离（米）。</summary>
    public float range;
    /// <summary>正面半角（度），全角 = 2 倍。</summary>
    public float halfAngle;
    /// <summary>前摇秒数。</summary>
    public float windup;
    /// <summary>后摇秒数（挥空时可加长）。</summary>
    public float recover;
    /// <summary>冷却秒数。</summary>
    public float cooldown;
    /// <summary>允许的垂直高差（米）。</summary>
    public float verticalReach;
}

/// <summary>
/// 追猎者攻击判定工具。纯静态数学，不持有状态。
/// 命中需要同时满足：高差、水平距离、正面扇形、眼睛到胸口无墙。
/// </summary>
public static class ChaserCombat
{
    public static readonly ChaserAttackProfile Slash = new ChaserAttackProfile
    {
        kind = ChaserAttackKind.Slash,
        range = 1.35f,
        halfAngle = 55f,      // 全角 110°
        windup = 0.45f,
        recover = 0.55f,
        cooldown = 1.4f,
        verticalReach = 1.2f
    };

    public static readonly ChaserAttackProfile Lunge = new ChaserAttackProfile
    {
        kind = ChaserAttackKind.Lunge,
        range = 2.0f,         // 冲刺终点判定半径
        halfAngle = 70f,      // 全角 140°
        windup = 0.35f,
        recover = 1.0f,
        cooldown = 6f,
        verticalReach = 1.2f
    };

    public static readonly ChaserAttackProfile Sweep = new ChaserAttackProfile
    {
        kind = ChaserAttackKind.Sweep,
        range = 2.2f,
        halfAngle = 100f,     // 全角 200°
        windup = 0.4f,
        recover = 1.2f,
        cooldown = 7f,
        verticalReach = 1.2f
    };

    public static ChaserAttackProfile Get(ChaserAttackKind kind)
    {
        if (kind == ChaserAttackKind.Slash) return Slash;
        if (kind == ChaserAttackKind.Lunge) return Lunge;
        return Sweep;
    }

    /// <summary>目标是否落在正面扇形内（只算水平面）。</summary>
    public static bool InCone(Vector3 origin, Vector3 forward, Vector3 point, float halfAngleDeg)
    {
        Vector3 f = new Vector3(forward.x, 0f, forward.z);
        Vector3 t = new Vector3(point.x - origin.x, 0f, point.z - origin.z);
        if (f.sqrMagnitude < 0.0001f || t.sqrMagnitude < 0.0001f) return true;
        return Vector3.Angle(f, t) <= halfAngleDeg;
    }

    /// <summary>
    /// 结算一次攻击。wallMask 只应包含静态墙体层；传 0 表示跳过视线检查。
    /// targetChest 用玩家胸口高度，避免脚下高低差误判。
    /// </summary>
    public static bool Resolve(Vector3 eye, Vector3 forward, Vector3 targetChest,
                               ChaserAttackProfile profile, int wallMask, float? verticalDelta = null)
    {
        Vector3 d = targetChest - eye;
        float vDelta = verticalDelta.HasValue ? verticalDelta.Value : Mathf.Abs(d.y);
        if (Mathf.Abs(vDelta) > profile.verticalReach) return false;

        float flatDist = new Vector3(d.x, 0f, d.z).magnitude;
        if (flatDist > profile.range) return false;

        if (!InCone(eye, forward, targetChest, profile.halfAngle)) return false;

        if (wallMask != 0 && Physics.Linecast(eye, targetChest, wallMask, QueryTriggerInteraction.Ignore))
            return false;

        return true;
    }
}
