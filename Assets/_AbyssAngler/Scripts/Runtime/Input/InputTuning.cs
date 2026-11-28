// 手势阈值资产（Resources/InputTuning.asset）：装机后直接在 Inspector 里调，不用改代码。捏合之外的距离阈值在 Logic/Defs.TUNING。
using UnityEngine;

namespace AbyssAngler
{
    [CreateAssetMenu(menuName = "鱼满堂/手势阈值")]
    public class InputTuning : ScriptableObject
    {
        [Header("捏合（拇指食指尖距离，滞回防抖）")] public float pinchOn = 0.028f; public float pinchOff = 0.042f;   // 11-27 改成《摘星》同事头显实测值（指尖关节在指腹里，捏紧时也有约 2 cm）
        [Header("丢一两帧时保持上一帧（秒）")] public float lostGrace = 0.15f;
        [Header("手平滑（秒，0 = 不平滑）")] public float smooth = 0.03f;

        static InputTuning cached;
        public static InputTuning Load() { if (cached) return cached; cached = Resources.Load<InputTuning>("InputTuning"); if (!cached) cached = CreateInstance<InputTuning>(); return cached; }
    }
}
