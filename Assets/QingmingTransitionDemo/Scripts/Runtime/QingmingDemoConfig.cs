using System.Collections.Generic;
using UnityEngine;

namespace QingmingTransitionDemo
{
    /// <summary>
    /// Persistent configuration asset storing modular crisis configs, exhibition mode,
    /// replaceable artwork, audio clips, fonts, and prefabs.
    /// Re-running Tools -> Qingming Demo -> Build Transition Demo Scene reads from this asset so
    /// user-assigned formal art, audio, and case toggles are never overwritten.
    /// </summary>
    [CreateAssetMenu(fileName = "QingmingDemoConfig", menuName = "Qingming Demo/Demo Config")]
    public class QingmingDemoConfig : ScriptableObject
    {
        [Header("0. 展台模式与三处模块化险情配置")]
        public ExhibitionMode exhibitionMode = ExhibitionMode.SingleCaseQuickPlay;
        public List<CrisisCaseConfig> crisisCases = new List<CrisisCaseConfig>();

        [Header("1. 2D 长卷与切片（支持多图无缝拼接高清长卷）")]
        public Sprite scrollFullSprite;
        [Tooltip("若填入多张切片（如张择端真迹分块），将按顺序横向无缝拼接，优先于单张 Scroll Full Sprite。")]
        public Sprite[] scrollSliceSprites;

        [Header("2. 三处热点平顺版图层与原画真迹对照图（顺序：船桅危悬 / 桥顶争道 / 陡坡惊车）")]
        public Sprite[] peacefulSprites = new Sprite[3];
        public Sprite[] originalDetailSprites = new Sprite[3];

        [Header("3. 轻绢本宣纸叠加纹理（Multiply 正片叠底）")]
        public Texture2D silkGrainTexture;
        [Range(0f, 0.35f)] public float silkGrainIntensity = 0.09f;

        [Header("4. 字体与正式 3D 场景预制体（可选）")]
        public Font customChineseFont;
        [Tooltip("可选：后续替换为正式虹桥 FBX / Prefab，留空则使用程序化宋风灰盒。")]
        public GameObject custom3DWorldPrefab;

        [Header("5. 音频素材槽位（留空自动静默跳过）")]
        public AudioClip scrollBgmClip;
        public AudioClip brushDipClip;
        public AudioClip resolveSealClip;
        public AudioClip riverAmbience3DClip;
        public AudioClip crowdAmbience3DClip;
    }
}
