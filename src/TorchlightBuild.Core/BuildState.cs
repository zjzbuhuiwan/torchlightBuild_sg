using System.ComponentModel;
using System.Runtime.CompilerServices;
using TorchlightBuild.Core.Calculation;
using TorchlightBuild.Core.Divinities;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.PactSpirits;
using TorchlightBuild.Core.Prisms;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core;

/// <summary>
/// BD 构建状态：保存单个角色的全部可调输入，是 UI 与计算引擎之间唯一的数据契约。
/// <para>
/// 单位约定：凡名称以 <c>Percent</c> 结尾的输入均使用“百分点”（例如 75 表示 75%，
/// 150 表示 150%）；计算层内部一律换算为小数（0.75、1.50）后再参与运算。
/// </para>
/// <para>
/// 默认值是“示例角色”数值（让骨架打开即有结果可看），<b>不代表任何真实 BD</b>；
/// 规则本身见 <c>AGENTS.md</c> 第 6 节。
/// </para>
/// </summary>
public sealed class BuildState : INotifyPropertyChanged
{
    // 扩展只用于文件往返，不参与 SG 计算。
    internal System.Text.Json.JsonElement? TlfExtras { get; set; }

    private int _level = 90;

    private double _strength;
    private double _dexterity;
    private double _intelligence;

    // ---------- 技能 / 点伤 ----------
    private string _mainSkillName = "占位主技能";
    private DamageKind _damageKind = DamageKind.Attack;
    private GameAttribute _skillAttributes = GameAttribute.Strength;
    private double _skillBaseDamage = 100;
    private double _baseSpeed = 1.2;
    private double _speedIncreasedPercent = 20;
    private double _increasedDamagePercent = 100;
    private double _moreDamagePercent = 20;
    private double _baseCritValue = GameConstants.DefaultBaseCritValue;
    private double _addedCritValue;
    private double _critValueIncreasedPercent = 100;
    private double _critDamagePercent = GameConstants.DefaultCritDamagePercent;

    // ---------- 移动 ----------
    private double _movementSpeedIncreasedPercent;

    // ---------- 防御 ----------
    private double _armor = 20000;
    private double _evasion = 3000;
    private double _fireResistancePercent = 60;
    private double _iceResistancePercent = 45;
    private double _lightningResistancePercent = 30;
    private double _erosionResistancePercent = 10;
    private double _resistanceCapBonusPercent;
    private double _lifeFlatBonus;
    private double _lifeIncreasedPercent = 50;
    private double _energyShieldFlatBonus = 600;
    private double _energyShieldIncreasedPercent = 100;
    private int _enemyLevel = 90;

    // ---------- 英雄与特性 ----------
    private string _selectedHeroId = DefaultHeroId;
    private HeroTraitSelection? _heroTraits;
    private double _rage = BaseMaxRage;
    private bool _isBerserk = true;
    private double _missingLifePercent;
    private double _berserkElapsedSeconds;
    private double _recentRageGained;

    public event PropertyChangedEventHandler? PropertyChanged;

    // ==================== 角色 ====================

    /// <summary>角色等级下限。</summary>
    public const int MinCharacterLevel = 1;

    /// <summary>角色等级上限。</summary>
    public const int MaxCharacterLevel = 100;

    /// <summary>角色等级默认值（超出 1 ~ 100 时重置为该值）。</summary>
    public const int DefaultCharacterLevel = 90;

    /// <summary>角色等级：范围 1 ~ 100，超出重置为 90；最大生命 = 50 + 13 × (等级 − 1)</summary>
    public int Level
    {
        get => _level;
        set
        {
            int normalized = value is >= MinCharacterLevel and <= MaxCharacterLevel ? value : DefaultCharacterLevel;
            int previous = _level;
            if (Set(ref _level, normalized) && previous != _level)
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(TalentPoints)));
            }
        }
    }

    /// <summary>可用天赋点 = 等级 − 1 + 16（写死，见 <see cref="GameConstants.TalentPointsForLevel"/>）；后续天赋页使用。</summary>
    public int TalentPoints => GameConstants.TalentPointsForLevel(_level);

    /// <summary>力量：仅对主属性包含力量的技能提供每点 +0.5% 额外伤害。</summary>
    public double Strength
    {
        get => _strength;
        set => Set(ref _strength, value);
    }

    /// <summary>敏捷：仅对主属性包含敏捷的技能提供每点 +0.5% 额外伤害。</summary>
    public double Dexterity
    {
        get => _dexterity;
        set => Set(ref _dexterity, value);
    }

    /// <summary>智慧：仅对主属性包含智慧的技能提供每点 +0.5% 额外伤害。</summary>
    public double Intelligence
    {
        get => _intelligence;
        set => Set(ref _intelligence, value);
    }

    // ==================== 技能 / 点伤 ====================

    /// <summary>主技能名称（仅展示，不参与计算）。</summary>
    public string MainSkillName
    {
        get => _mainSkillName;
        set => Set(ref _mainSkillName, value ?? string.Empty);
    }

    /// <summary>点伤类型：攻击 / 法术 / 持续点伤（三者基础来源与结算方式不同）。</summary>
    public DamageKind DamageKind
    {
        get => _damageKind;
        set => Set(ref _damageKind, value);
    }

    /// <summary>技能的主属性（可多选）；关联属性点每点 +0.5% 额外伤害，多主属性先叠加点数。</summary>
    public GameAttribute SkillAttributes
    {
        get => _skillAttributes;
        set => Set(ref _skillAttributes, value);
    }

    /// <summary>
    /// 基础点伤。含义随 <see cref="DamageKind"/> 变化：
    /// 攻击 = 武器基础点伤；法术 = 技能基础点伤；持续点伤 = 每秒基础持续点伤。
    /// </summary>
    public double SkillBaseDamage
    {
        get => _skillBaseDamage;
        set => Set(ref _skillBaseDamage, value);
    }

    /// <summary>
    /// 基础速度（次/秒）：攻击 = 武器基础攻击速度；法术 = 技能基础施法速度；持续点伤不使用。
    /// 每秒输出间隔 = 1 / (基础速度 × (1 + 速度提高%))。
    /// </summary>
    public double BaseSpeed
    {
        get => _baseSpeed;
        set => Set(ref _baseSpeed, value);
    }

    /// <summary>攻速 / 施法速度提高（普通百分比，单位：百分点）。</summary>
    public double SpeedIncreasedPercent
    {
        get => _speedIncreasedPercent;
        set => Set(ref _speedIncreasedPercent, value);
    }

    /// <summary>增伤（加法区间），单位：百分点。</summary>
    public double IncreasedDamagePercent
    {
        get => _increasedDamagePercent;
        set => Set(ref _increasedDamagePercent, value);
    }

    /// <summary>更多伤害（独立乘区），单位：百分点。</summary>
    public double MoreDamagePercent
    {
        get => _moreDamagePercent;
        set => Set(ref _moreDamagePercent, value);
    }

    /// <summary>基础暴击值：默认为 500（法术技能默认 500；攻击技能取武器基础暴击值）。</summary>
    public double BaseCritValue
    {
        get => _baseCritValue;
        set => Set(ref _baseCritValue, value);
    }

    /// <summary>固定暴击值加成（直接加到基础暴击值上）。</summary>
    public double AddedCritValue
    {
        get => _addedCritValue;
        set => Set(ref _addedCritValue, value);
    }

    /// <summary>暴击值百分比提高（普通百分比，单位：百分点）。</summary>
    public double CritValueIncreasedPercent
    {
        get => _critValueIncreasedPercent;
        set => Set(ref _critValueIncreasedPercent, value);
    }

    /// <summary>暴击伤害：默认 150%（即 1.5 倍）；单位：百分点。</summary>
    public double CritDamagePercent
    {
        get => _critDamagePercent;
        set => Set(ref _critDamagePercent, value);
    }

    // ==================== 移动 ====================

    /// <summary>移动速度提高（百分比，单位：百分点）。基础移动速度 6.5 米/秒。</summary>
    public double MovementSpeedIncreasedPercent
    {
        get => _movementSpeedIncreasedPercent;
        set => Set(ref _movementSpeedIncreasedPercent, value);
    }

    // ==================== 防御 ====================

    /// <summary>护甲值（来自装备 / 天赋等；玩家初始 0，下限 0）。</summary>
    public double Armor
    {
        get => _armor;
        set => Set(ref _armor, value);
    }

    /// <summary>额外闪避值（装备 / 天赋等提供；等级自身提供 2 点/级，由计算层加上）。</summary>
    public double Evasion
    {
        get => _evasion;
        set => Set(ref _evasion, value);
    }

    /// <summary>火焰抗性，单位：百分点（基础 0，上限受抗性上限约束）。</summary>
    public double FireResistancePercent
    {
        get => _fireResistancePercent;
        set => Set(ref _fireResistancePercent, value);
    }

    /// <summary>冰冷抗性，单位：百分点。</summary>
    public double IceResistancePercent
    {
        get => _iceResistancePercent;
        set => Set(ref _iceResistancePercent, value);
    }

    /// <summary>闪电抗性，单位：百分点。</summary>
    public double LightningResistancePercent
    {
        get => _lightningResistancePercent;
        set => Set(ref _lightningResistancePercent, value);
    }

    /// <summary>腐蚀抗性，单位：百分点。</summary>
    public double ErosionResistancePercent
    {
        get => _erosionResistancePercent;
        set => Set(ref _erosionResistancePercent, value);
    }

    /// <summary>抗性上限提高（百分点）：基础上限 60%，最高可提高到 90%。</summary>
    public double ResistanceCapBonusPercent
    {
        get => _resistanceCapBonusPercent;
        set => Set(ref _resistanceCapBonusPercent, value);
    }

    /// <summary>额外最大生命（固定值，来自词条 / 装备等）。</summary>
    public double LifeFlatBonus
    {
        get => _lifeFlatBonus;
        set => Set(ref _lifeFlatBonus, value);
    }

    /// <summary>最大生命提高（普通百分比，单位：百分点）。</summary>
    public double LifeIncreasedPercent
    {
        get => _lifeIncreasedPercent;
        set => Set(ref _lifeIncreasedPercent, value);
    }

    /// <summary>额外最大护盾（固定值，来自词条 / 装备等；玩家初始无护盾）。</summary>
    public double EnergyShieldFlatBonus
    {
        get => _energyShieldFlatBonus;
        set => Set(ref _energyShieldFlatBonus, value);
    }

    /// <summary>最大护盾提高（普通百分比，单位：百分点）。</summary>
    public double EnergyShieldIncreasedPercent
    {
        get => _energyShieldIncreasedPercent;
        set => Set(ref _energyShieldIncreasedPercent, value);
    }

    /// <summary>用于计算的敌人等级（护甲公式取 Min(等级, 90)，怪物命中值查表）。</summary>
    public int EnemyLevel
    {
        get => _enemyLevel;
        set => Set(ref _enemyLevel, Math.Max(1, value));
    }

    // ==================== 配置项：自身祝福与怪物属性 ====================

    private bool _isFocusBlessingEnabled;
    private int _focusBlessingStacks;
    private bool _isTenacityBlessingEnabled;
    private int _tenacityBlessingStacks;
    private bool _isAgilityBlessingEnabled;
    private int _agilityBlessingStacks;
    private bool _isDivineGiftEnabled = true;
    private int _divineGiftConsumedFocusStacks;
    private bool _isDamageLuckyEnabled;
    private bool _isDamageSuperLuckyEnabled;
    private string? _selectedCalculatorSkillId;
    private int _selectedCalculatorSkillRow = -1;
    private bool _selectedCalculatorSkillIsPassive;
    private double _monsterArmor = GameConstants.DefaultMonsterArmor;
    private double _monsterResistancePercent = GameConstants.DefaultMonsterResistancePercent;
    private double _spellBurstTriggersPerSecond = GameConstants.DefaultSpellBurstTriggersPerSecond;
    private bool _isMonsterFrostbitten;
    private bool _isMonsterParalyzed;
    private int _monsterParalysisStacks = GameConstants.DefaultParalysisStacks;
    private bool _isMonsterIgnited;
    private bool _isMonsterTrauma;
    private bool _isMonsterWithered;
    private double _recentManaConsumed;
    private double _sealedMana;
    private double _sealedLife;
    private bool _hasBond;
    private int _bondStacks;
    private int _deflectionStacks;
    private int _fortitudeStacks;
    private bool _isStationary;
    private bool _isNearEnemyCombat = true;
    private bool _monsterParalysisControl;
    private bool _monsterFrail;
    private bool _monsterFireInfiltration;
    private bool _monsterLightningInfiltration;
    private bool _monsterColdInfiltration;
    private bool _characterSpellAggression;
    private bool _characterAttackAggression;
    private bool _characterFerocity;
    private bool _characterProfane;
    private bool _characterTorment;
    private bool _characterFightingWill;
    private bool _characterBlur;
    private bool _characterBarrier;
    private bool _useManualHeat;
    private double _manualHeatStacks;

    /// <summary>配置项（自身祝福 / 怪物属性）任一变更时额外发出的聚合 PropertyChanged 属性名，供计算页统一标脏。</summary>
    public const string ConfigurationPropertyName = "Configuration";

    private void OnConfigurationChanged()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(ConfigurationPropertyName));

    /// <summary>勾选后读取自身聚能祝福层数配置并参与计算；未勾选不注入聚能基础效果、不覆盖其条件词缀。</summary>
    public bool IsFocusBlessingEnabled
    {
        get => _isFocusBlessingEnabled;
        set { if (Set(ref _isFocusBlessingEnabled, value)) OnConfigurationChanged(); }
    }

    /// <summary>聚能祝福层数（下限 0，仅勾选读取时生效）。</summary>
    public int FocusBlessingStacks
    {
        get => _focusBlessingStacks;
        set { if (Set(ref _focusBlessingStacks, Math.Max(0, value))) OnConfigurationChanged(); }
    }

    /// <summary>勾选后读取自身坚韧祝福层数配置并参与计算。</summary>
    public bool IsTenacityBlessingEnabled
    {
        get => _isTenacityBlessingEnabled;
        set { if (Set(ref _isTenacityBlessingEnabled, value)) OnConfigurationChanged(); }
    }

    /// <summary>坚韧祝福层数（下限 0，仅勾选读取时生效）。</summary>
    public int TenacityBlessingStacks
    {
        get => _tenacityBlessingStacks;
        set { if (Set(ref _tenacityBlessingStacks, Math.Max(0, value))) OnConfigurationChanged(); }
    }

    /// <summary>勾选后读取自身灵动祝福层数配置并参与计算。</summary>
    public bool IsAgilityBlessingEnabled
    {
        get => _isAgilityBlessingEnabled;
        set { if (Set(ref _isAgilityBlessingEnabled, value)) OnConfigurationChanged(); }
    }

    /// <summary>灵动祝福层数（下限 0，仅勾选读取时生效）。</summary>
    public int AgilityBlessingStacks
    {
        get => _agilityBlessingStacks;
        set { if (Set(ref _agilityBlessingStacks, Math.Max(0, value))) OnConfigurationChanged(); }
    }

    /// <summary>
    /// 神赐是否生效（默认 true，常驻口径）：勾选时读取「本次神赐消耗的聚能祝福层数」，
    /// 特技树（众神之伟智）按神赐消耗聚能祝福的层数计算神赐相关增益（满层聚能额外伤害、轮回 / 告别的每层叠层、人造月亮等）。
    /// </summary>
    public bool IsDivineGiftEnabled
    {
        get => _isDivineGiftEnabled;
        set { if (Set(ref _isDivineGiftEnabled, value)) OnConfigurationChanged(); }
    }

    /// <summary>
    /// 本次神赐消耗的聚能祝福层数（下限 0；默认由配置页初始化为聚能祝福上限并跟随上限变化，可手动调低）。
    /// </summary>
    public int DivineGiftConsumedFocusStacks
    {
        get => _divineGiftConsumedFocusStacks;
        set { if (Set(ref _divineGiftConsumedFocusStacks, Math.Max(0, value))) OnConfigurationChanged(); }
    }

    /// <summary>
    /// 伤害幸运（配置项输入，默认不勾选）：伤害随机值 roll 两次取较高值，
    /// 基础点伤（技能面板 / 武器基础 / 附加点伤）区间不再取均值，改按 E[max(2 次)] = 下限 + 2/3 × (上限 − 下限) 计算。
    /// 若特性 / 词缀等外部来源授予伤害幸运，配置页复选框锁定勾选（见 <see cref="Calculation.DamageLuckResolver"/>）。
    /// </summary>
    public bool IsDamageLuckyEnabled
    {
        get => _isDamageLuckyEnabled;
        set { if (Set(ref _isDamageLuckyEnabled, value)) OnConfigurationChanged(); }
    }

    /// <summary>
    /// 伤害特别幸运（配置项输入，默认不勾选）：伤害随机值 roll 三次取最高值，
    /// 基础点伤区间按 E[max(3 次)] = 下限 + 3/4 × (上限 − 下限) 计算（覆盖伤害幸运）。
    /// </summary>
    public bool IsDamageSuperLuckyEnabled
    {
        get => _isDamageSuperLuckyEnabled;
        set { if (Set(ref _isDamageSuperLuckyEnabled, value)) OnConfigurationChanged(); }
    }

    /// <summary>计算页当前所选主动技能 / 挂载辅助技能变化时的通知属性名（供配置页刷新幸运来源锁定状态）。</summary>
    public const string SelectedCalculatorSkillPropertyName = "SelectedCalculatorSkill";

    /// <summary>计算页当前所选主动技能 id（未选择为 null；仅用于幸运来源识别与配置页锁定提示）。</summary>
    public string? SelectedCalculatorSkillId => _selectedCalculatorSkillId;

    /// <summary>计算页当前所选主动技能所在的行（未选择为 -1）。对被动技能行同样有效，需配合 <see cref="SelectedCalculatorSkillIsPassive"/> 使用。</summary>
    public int SelectedCalculatorSkillRow => _selectedCalculatorSkillRow;

    /// <summary>计算页当前所选技能是否来自被动技能栏（如召唤魔灵类被动技能）。</summary>
    public bool SelectedCalculatorSkillIsPassive => _selectedCalculatorSkillIsPassive;

    /// <summary>记录计算页当前所选技能行（id 或行变化时发出 <see cref="SelectedCalculatorSkillPropertyName"/> 通知）。</summary>
    public void SetSelectedCalculatorSkill(string? skillId, int row, bool isPassive = false)
    {
        string? nextId = string.IsNullOrWhiteSpace(skillId) ? null : skillId;
        int nextRow = nextId is null ? -1 : row;
        bool nextIsPassive = nextId is not null && isPassive;
        if (string.Equals(_selectedCalculatorSkillId, nextId, StringComparison.Ordinal)
            && _selectedCalculatorSkillRow == nextRow
            && _selectedCalculatorSkillIsPassive == nextIsPassive)
        {
            return;
        }

        _selectedCalculatorSkillId = nextId;
        _selectedCalculatorSkillRow = nextRow;
        _selectedCalculatorSkillIsPassive = nextIsPassive;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(SelectedCalculatorSkillPropertyName));
    }

    // ==================== 配置项：角色状态（偏斜 / 强硬） ====================

    /// <summary>当前偏斜层数（配置项输入，默认 0，按编年史最大上限 10 层夹取；每层使受到的击中伤害额外 -6%）。</summary>
    public int DeflectionStacks
    {
        get => _deflectionStacks;
        set { if (Set(ref _deflectionStacks, Math.Clamp(value, 0, GameConstants.DeflectionAbsoluteMaxStacks))) OnConfigurationChanged(); }
    }

    /// <summary>当前强硬层数（配置项输入，默认 0；每层使受到的击中伤害额外 -5%，持续 10 秒；基础上限 3 层，装备 / 天赋可提高）。</summary>
    public int FortitudeStacks
    {
        get => _fortitudeStacks;
        set { if (Set(ref _fortitudeStacks, Math.Clamp(value, 0, 20))) OnConfigurationChanged(); }
    }

    /// <summary>是否处于停止移动状态（配置项角色状态；供自缚枷锁等“停止移动后”条件使用）。</summary>
    public bool IsStationary
    {
        get => _isStationary;
        set { if (Set(ref _isStationary, value)) OnConfigurationChanged(); }
    }

    /// <summary>配置项：是否处于近处作战（默认勾选；影响「对近处的敌人…」类条件增伤词缀）。</summary>
    public bool IsNearEnemyCombat
    {
        get => _isNearEnemyCombat;
        set { if (Set(ref _isNearEnemyCombat, value)) OnConfigurationChanged(); }
    }

    // ==================== 配置项：编年史状态（怪物 5 类 / 角色 8 类，默认满层） ====================

    /// <summary>怪物是否拥有「瘫痪」（控制类状态）：受到的伤害增加 15% × 实际瘫痪效果（含控制类状态效果）。</summary>
    public bool IsMonsterParalysisControl
    {
        get => _monsterParalysisControl;
        set { if (Set(ref _monsterParalysisControl, value)) OnConfigurationChanged(); }
    }

    /// <summary>怪物是否拥有「软弱」：受到的法术伤害额外提高 15% × 实际软弱效果。</summary>
    public bool IsMonsterFrail
    {
        get => _monsterFrail;
        set { if (Set(ref _monsterFrail, value)) OnConfigurationChanged(); }
    }

    /// <summary>怪物是否拥有「火焰渗透」：受到的火焰伤害额外提高 13% × 实际火焰渗透效果。</summary>
    public bool IsMonsterFireInfiltration
    {
        get => _monsterFireInfiltration;
        set { if (Set(ref _monsterFireInfiltration, value)) OnConfigurationChanged(); }
    }

    /// <summary>怪物是否拥有「闪电渗透」：受到的闪电伤害额外提高 13% × 实际闪电渗透效果。</summary>
    public bool IsMonsterLightningInfiltration
    {
        get => _monsterLightningInfiltration;
        set { if (Set(ref _monsterLightningInfiltration, value)) OnConfigurationChanged(); }
    }

    /// <summary>怪物是否拥有「冰冷渗透」：受到的冰冷伤害额外提高 13% × 实际冰冷渗透效果。</summary>
    public bool IsMonsterColdInfiltration
    {
        get => _monsterColdInfiltration;
        set { if (Set(ref _monsterColdInfiltration, value)) OnConfigurationChanged(); }
    }

    /// <summary>角色是否拥有「法术激进」：施法速度与法术伤害额外提高 7% × 实际法术激进效果。</summary>
    public bool IsCharacterSpellAggression
    {
        get => _characterSpellAggression;
        set { if (Set(ref _characterSpellAggression, value)) OnConfigurationChanged(); }
    }

    /// <summary>角色是否拥有「攻击激进」：攻击速度与攻击伤害额外提高 5% × 实际攻击激进效果，移动速度提高 10%。</summary>
    public bool IsCharacterAttackAggression
    {
        get => _characterAttackAggression;
        set { if (Set(ref _characterAttackAggression, value)) OnConfigurationChanged(); }
    }

    /// <summary>角色是否拥有「刚猛」：额外 +10% 物理伤害、额外 -3% 受到的伤害 × 实际刚猛效果。</summary>
    public bool IsCharacterFerocity
    {
        get => _characterFerocity;
        set { if (Set(ref _characterFerocity, value)) OnConfigurationChanged(); }
    }

    /// <summary>角色是否拥有「邪祟」：腐蚀伤害额外提高 7% × 实际邪祟效果（凋零与恶化持续时间亦额外提高 7%）。</summary>
    public bool IsCharacterProfane
    {
        get => _characterProfane;
        set { if (Set(ref _characterProfane, value)) OnConfigurationChanged(); }
    }

    /// <summary>角色是否拥有「折磨」（默认满层 3 层）：每层使造成的持续伤害额外提高 5% × 实际折磨效果。</summary>
    public bool IsCharacterTorment
    {
        get => _characterTorment;
        set { if (Set(ref _characterTorment, value)) OnConfigurationChanged(); }
    }

    /// <summary>角色是否拥有「战意」（默认满值 100 点）：每点 +2% 暴击值 × 实际战意效果。</summary>
    public bool IsCharacterFightingWill
    {
        get => _characterFightingWill;
        set { if (Set(ref _characterFightingWill, value)) OnConfigurationChanged(); }
    }

    /// <summary>角色是否拥有「迷踪」（默认满值 100 点）：每点 +0.25% 几率避免伤害 × 实际迷踪效果。</summary>
    public bool IsCharacterBlur
    {
        get => _characterBlur;
        set { if (Set(ref _characterBlur, value)) OnConfigurationChanged(); }
    }

    /// <summary>角色是否拥有「屏障」：吸收相当于最大生命与最大护盾之和 20% 的防御罩，吸收受到击中伤害的 50%。</summary>
    public bool IsCharacterBarrier
    {
        get => _characterBarrier;
        set { if (Set(ref _characterBarrier, value)) OnConfigurationChanged(); }
    }

    /// <summary>配置项·英雄独立变量（枪3）：是否使用手动有效升温层数覆盖自动温度循环。</summary>
    public bool UseManualHeat
    {
        get => _useManualHeat;
        set { if (Set(ref _useManualHeat, value)) OnConfigurationChanged(); }
    }

    /// <summary>配置项·英雄独立变量（枪3）：手动有效升温层数（0 ~ 200）。</summary>
    public double ManualHeatStacks
    {
        get => _manualHeatStacks;
        set { if (Set(ref _manualHeatStacks, Math.Clamp(value, 0, 200))) OnConfigurationChanged(); }
    }

    // ==================== 配置项：怪物属性 ====================

    /// <summary>怪物护甲（配置项输入，默认 27273，下限 0，非有限值回退默认）。</summary>
    public double MonsterArmor
    {
        get => _monsterArmor;
        set { if (Set(ref _monsterArmor, double.IsNaN(value) || double.IsInfinity(value) ? GameConstants.DefaultMonsterArmor : Math.Max(0, value))) OnConfigurationChanged(); }
    }

    /// <summary>怪物抗性（百分点，火焰/冰霜/闪电/腐蚀共用基准，默认 30；允许负值，非有限值回退默认）。</summary>
    public double MonsterResistancePercent
    {
        get => _monsterResistancePercent;
        set { if (Set(ref _monsterResistancePercent, double.IsNaN(value) || double.IsInfinity(value) ? GameConstants.DefaultMonsterResistancePercent : value)) OnConfigurationChanged(); }
    }

    /// <summary>配置项「每秒迸发触发次数」（0.5 ~ 30 次/秒，默认 0.5；非有限值回退默认，超界钳制）。</summary>
    public double SpellBurstTriggersPerSecond
    {
        get => _spellBurstTriggersPerSecond;
        set
        {
            double clamped = double.IsNaN(value) || double.IsInfinity(value)
                ? GameConstants.DefaultSpellBurstTriggersPerSecond
                : Math.Clamp(value, GameConstants.MinSpellBurstTriggersPerSecond, GameConstants.MaxSpellBurstTriggersPerSecond);
            if (Set(ref _spellBurstTriggersPerSecond, clamped)) OnConfigurationChanged();
        }
    }

    /// <summary>
    /// 怪物是否被冰结（配置项输入，默认不勾选）。勾选后按「冰结值 = 基础 10 + 词缀合计，封顶 120 / 突破 200」计算
    /// 每 1 点冰结值额外 +1% 受到冰冷伤害的冰结增伤（独立额外乘区，仅作用于冰霜元素）。
    /// </summary>
    public bool IsMonsterFrostbitten
    {
        get => _isMonsterFrostbitten;
        set { if (Set(ref _isMonsterFrostbitten, value)) OnConfigurationChanged(); }
    }

    /// <summary>
    /// 怪物是否被麻痹（配置项输入，默认不勾选）。勾选后按当前麻痹层数计算：
    /// 每层使敌人受到的闪电伤害额外 +5% × 实际麻痹效果（独立额外乘区，仅作用于闪电元素）；层数上限 10。
    /// 静态计算直接取填写的层数快照，不模拟命中施加概率、10% 生命护盾阈值补层与 2 秒逐层衰减。
    /// </summary>
    public bool IsMonsterParalyzed
    {
        get => _isMonsterParalyzed;
        set { if (Set(ref _isMonsterParalyzed, value)) OnConfigurationChanged(); }
    }

    /// <summary>怪物当前麻痹层数（1–10 层，默认 10 层；仅勾选 <see cref="IsMonsterParalyzed"/> 时生效）。</summary>
    public int MonsterParalysisStacks
    {
        get => _monsterParalysisStacks;
        set { if (Set(ref _monsterParalysisStacks, Math.Clamp(value, 1, GameConstants.MaxParalysisStacks))) OnConfigurationChanged(); }
    }

    /// <summary>怪物是否被点燃（配置项，默认不勾选；用于真实之焰 / 卑劣等核心天赋）。</summary>
    public bool IsMonsterIgnited
    {
        get => _isMonsterIgnited;
        set { if (Set(ref _isMonsterIgnited, value)) OnConfigurationChanged(); }
    }

    /// <summary>怪物是否被创伤（配置项，默认不勾选；用于卑劣）。</summary>
    public bool IsMonsterTrauma
    {
        get => _isMonsterTrauma;
        set { if (Set(ref _isMonsterTrauma, value)) OnConfigurationChanged(); }
    }

    /// <summary>怪物是否被凋零（配置项，默认不勾选；用于卑劣）。</summary>
    public bool IsMonsterWithered
    {
        get => _isMonsterWithered;
        set { if (Set(ref _isMonsterWithered, value)) OnConfigurationChanged(); }
    }

    /// <summary>配置项「最近消耗魔力」（默认 0；用于核心天赋「养精蓄锐」每 50 点附加 1 点最大护盾）。</summary>
    public double RecentManaConsumed
    {
        get => _recentManaConsumed;
        set { if (Set(ref _recentManaConsumed, double.IsNaN(value) || double.IsInfinity(value) ? 0 : Math.Max(0, value))) OnConfigurationChanged(); }
    }

    /// <summary>配置项「已封印魔力」（默认 0；用于核心天赋「结界」）。</summary>
    public double SealedMana
    {
        get => _sealedMana;
        set { if (Set(ref _sealedMana, double.IsNaN(value) || double.IsInfinity(value) ? 0 : Math.Max(0, value))) OnConfigurationChanged(); }
    }

    /// <summary>配置项「已封印生命」（默认 0；用于核心天赋「结界」）。</summary>
    public double SealedLife
    {
        get => _sealedLife;
        set { if (Set(ref _sealedLife, double.IsNaN(value) || double.IsInfinity(value) ? 0 : Math.Max(0, value))) OnConfigurationChanged(); }
    }

    /// <summary>配置项：是否拥有纽带（默认不勾选；拥有纽带时生效所有纽带相关词缀）。</summary>
    public bool HasBond
    {
        get => _hasBond;
        set { if (Set(ref _hasBond, value)) OnConfigurationChanged(); }
    }

    /// <summary>配置项：纽带层数（默认 0，下限 0；计算时按当前纽带层数上限夹取）。</summary>
    public int BondStacks
    {
        get => _bondStacks;
        set { if (Set(ref _bondStacks, Math.Clamp(value, 0, 10))) OnConfigurationChanged(); }
    }

    // ==================== 英雄与英雄特性 ====================

    /// <summary>默认英雄 id：神谕者 希雅 · 众神之伟智（用户口语常称“众生之伟智”）。</summary>
    public const string DefaultHeroId = "Wisdom_of_The_Gods";

    /// <summary>当前选中的英雄 id（对应 <see cref="HeroDatabase"/> 中的 <see cref="Hero.Id"/>）；默认为 <see cref="DefaultHeroId"/>。</summary>
    public string SelectedHeroId
    {
        get => _selectedHeroId;
        set => Set(ref _selectedHeroId, value ?? string.Empty);
    }

    /// <summary>
    /// 当前英雄的特性选择器（基础特性 + 已点亮的特性 + 剩余特性点）。
    /// 选择变化后由界面调用 <see cref="NotifyHeroTraitsChanged"/> 通知订阅者（如「计算」页）。
    /// </summary>
    public HeroTraitSelection? HeroTraits
    {
        get => _heroTraits;
        set
        {
            if (ReferenceEquals(_heroTraits, value))
            {
                return;
            }

            _heroTraits = value;
            NotifyHeroTraitsChanged();
        }
    }

    /// <summary>特性选择在 <see cref="HeroTraitSelection"/> 内发生变化后，通知外部（计算页等）刷新。</summary>
    public void NotifyHeroTraitsChanged()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(HeroTraits)));

    /// <summary>狂人怒气上限的基础值（初始上限 100；后续装备 / 天赋加成预留扩展）。</summary>
    public const double BaseMaxRage = 100;

    /// <summary>当前怒气（0 ~ <see cref="BaseMaxRage"/>，狂人两系特性共用）。</summary>
    public double Rage
    {
        get => _rage;
        set
        {
            double normalized = double.IsNaN(value) || double.IsInfinity(value)
                ? BaseMaxRage
                : Math.Clamp(value, 0, BaseMaxRage);
            Set(ref _rage, normalized);
        }
    }

    /// <summary>是否处于暴气状态（与怒气值分别输入；暴气会令怒气提供的伤害 / 移速 / 暴击值收益翻倍）。</summary>
    public bool IsBerserk
    {
        get => _isBerserk;
        set => Set(ref _isBerserk, value);
    }

    /// <summary>狂人2·怒影：当前已损生命百分比（0 ~ 99，用于歇斯底里等规则）。</summary>
    public double MissingLifePercent
    {
        get => _missingLifePercent;
        set
        {
            double normalized = double.IsNaN(value) || double.IsInfinity(value)
                ? 0
                : Math.Clamp(value, 0, 99);
            Set(ref _missingLifePercent, normalized);
        }
    }

    /// <summary>狂人2·怒影：本次暴气已持续秒数（用于斗气化形 5 秒后解除缴械）。</summary>
    public double BerserkElapsedSeconds
    {
        get => _berserkElapsedSeconds;
        set
        {
            double normalized = double.IsNaN(value) || double.IsInfinity(value)
                ? 0
                : Math.Clamp(value, 0, 999);
            Set(ref _berserkElapsedSeconds, normalized);
        }
    }

    /// <summary>狂人2·怒影：最近 4 秒内获得的怒气（用于斗气化形层数）。</summary>
    public double RecentRageGained
    {
        get => _recentRageGained;
        set
        {
            double normalized = double.IsNaN(value) || double.IsInfinity(value)
                ? 0
                : Math.Clamp(value, 0, 9999);
            Set(ref _recentRageGained, normalized);
        }
    }

    /// <summary>捕获英雄特性 / 怒气 / 暴气的不可变快照，供后台计算线程使用。</summary>
    public HeroTraitSnapshot? CaptureHeroTraitSnapshot() => HeroTraitSnapshot.Capture(this);

    // ==================== 追忆（槽位 1 / 2 / 3） ====================

    private readonly MemoryLoadout _memories = new();

    /// <summary>
    /// 三个追忆槽位（1 本源的追忆 / 2 守己的追忆 / 3 奋进的追忆）的装配状态；槽位 0 暂不可选。
    /// 默认为空装配（不引入任何追忆加成）；界面启动时由角色页应用 <see cref="MemoryDefaults"/> 默认装配。
    /// 修改后调用 <see cref="NotifyMemoriesChanged"/> 通知计算层重算。
    /// </summary>
    public MemoryLoadout Memories => _memories;

    /// <summary>
    /// 指定追忆是否被携带（槽位 1 / 2 / 3 各固定携带一件追忆）。
    /// 每携带一个追忆：树状特性天赋点 +1（<see cref="HeroTraitSelection.PointsTotal"/>）；非树状英雄对应需求等级的特性组被激活（45 ↔ 本源、60 ↔ 守己、75 ↔ 奋进）。
    /// </summary>
    public bool IsMemoryCarried(MemoryKind kind) => _memories.IsCarried(kind);

    /// <summary>携带的追忆数量（1 / 2 / 3 号槽位各 1 件，当前固定为 3；树状特性每携带一个追忆天赋点 +1）。</summary>
    public int CarriedMemoryCount => _memories.CarriedCount;

    /// <summary>
    /// 指定追忆为「对应特性」提供的英雄特性等级加成（强化 30 / 50 级各 +1，加上该追忆词条「英雄特性等级」固定值）。
    /// 对应关系（树状与非树状通用，按需求等级）：本源的追忆 ↔ 45 级特性、守己的追忆 ↔ 60 级特性、奋进的追忆 ↔ 75 级特性。
    /// </summary>
    public int MemoryTraitLevelBonusFor(MemoryKind kind) => _memories.IsCarried(kind) ? _memories.TraitLevelBonusFor(kind) : 0;

    /// <summary>指定追忆对应特性的当前等级 = 基础 1 级 + 该追忆提供的加成。</summary>
    public int TraitLevelForMemory(MemoryKind kind) => 1 + MemoryTraitLevelBonusFor(kind);

    /// <summary>
    /// 指定特性当前的特性等级（供「计算」页把已选特性列为词条时使用）：
    /// 基础特性（需求等级 1）固定 1 级；其余 = 基础 1 级 + 对应追忆提供的加成（45 ↔ 本源、60 ↔ 守己、75 ↔ 奋进），
    /// 不超过该特性的最高档；未携带对应追忆时也为 1 级。
    /// </summary>
    public int TraitRankFor(HeroTrait trait)
    {
        ArgumentNullException.ThrowIfNull(trait);

        if (trait.IsBase)
        {
            int baseMax = Math.Max(1, trait.MaxTier);
            return Math.Clamp(1 + _memories.BaseTraitLevelBonus, 1, baseMax);
        }

        MemoryKind? kind = _heroTraits?.Hero.MemoryKindForTrait(trait);
        if (kind is null || !IsMemoryCarried(kind.Value))
        {
            return 1;
        }

        int max = Math.Max(1, trait.MaxTier);
        return Math.Clamp(1 + MemoryTraitLevelBonusFor(kind.Value), 1, max);
    }

    /// <summary>追忆装配发生变化后，通知外部（计算页、特性展示等）刷新。</summary>
    public void NotifyMemoriesChanged()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Memories)));

    // ==================== 药香师特性（药材选择与计算规则） ====================

    private readonly SageTraitLoadout _sageTraits = new();

    /// <summary>
    /// 药香师｜赛琪的药材选择与额外灵药技能效果来源（仅在选中 <see cref="SageTraitCalculator.HeroId"/> 时参与计算）。
    /// 伤害 / 防御 / 功能 / 特殊药材各自为单一枚举值，天然满足「各选一项、同类互斥」。
    /// </summary>
    public SageTraitLoadout SageTraits => _sageTraits;

    /// <summary>药香师药材或额外加成发生变化后，通知「计算」页刷新。</summary>
    public void NotifySageTraitsChanged()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SageTraits)));

    // ==================== 装备（装备页） ====================

    private readonly EquipmentLoadout _equipment = new();

    /// <summary>装备库与 10 个已装备槽位的装配状态（装备页与「计算」页共享同一实例）。</summary>
    public EquipmentLoadout Equipment => _equipment;

    /// <summary>装备穿戴 / 卸下 / 移除 / 词缀保存后通知外部（计算页等）刷新。</summary>
    public void NotifyEquipmentChanged()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Equipment)));

    // ==================== 天赋（天赋页） ====================

    private readonly TalentLoadout _talents = new();

    /// <summary>
    /// 4 个天赋板槽位（1 ~ 4 号）的装配与加点状态；4 块板共享 <see cref="TalentPoints"/>（等级 − 1 + 16）。
    /// 加点 / 减点 / 核心天赋选择 / 重选天赋板后由界面调用 <see cref="NotifyTalentsChanged"/> 通知订阅者。
    /// </summary>
    public TalentLoadout Talents => _talents;

    /// <summary>天赋加点状态发生变化后通知外部刷新。</summary>
    public void NotifyTalentsChanged()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Talents)));

    // ==================== 技能（技能页） ====================

    private readonly SkillLoadout _skills = new();

    /// <summary>技能页技能栏装配（主动 5 行 + 被动 4 行），与「计算」页选择技能共享同一实例。</summary>
    public SkillLoadout Skills => _skills;

    /// <summary>技能栏主技能选择 / 清空后通知外部（计算页等）刷新可选技能列表。</summary>
    public void NotifySkillsChanged()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Skills)));

    // ==================== 神格（冥王的神格，神格页） ====================

    private readonly NetherKingDivinityLoadout _divinities = new(NetherKingDivinityDatabase.Default.SlotCount);

    /// <summary>
    /// 当前安装的冥王神格（每名角色最多 1 枚，完整神格 3 个冥王天赋点孔位）；
    /// 与神格页共用同一实例，新增 / 移除 / 更换词缀后调用 <see cref="NotifyDivinitiesChanged"/>。
    /// </summary>
    public NetherKingDivinityLoadout Divinities => _divinities;

    /// <summary>冥王神格安装状态或孔位词缀变化后通知外部（如「计算」页）刷新。</summary>
    public void NotifyDivinitiesChanged()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Divinities)));

    // ==================== 神格棋盘（神格页） ====================

    private readonly DivinitySlateLoadout _divinitySlates = new();

    /// <summary>神格页 24 格棋盘与石板词条选择状态（含复制结算）；摆放 / 编辑 / 移除后调用 <see cref="NotifyDivinitySlatesChanged"/>。</summary>
    public DivinitySlateLoadout DivinitySlates => _divinitySlates;

    /// <summary>神格棋盘或石板词条变化后通知外部（如「计算」页）刷新。</summary>
    public void NotifyDivinitySlatesChanged()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(DivinitySlates)));

    // ==================== 契灵与宿命（契灵页） ====================

    private readonly PactSpiritLoadout _pactSpiritLoadout = new(PactSpiritLoadout.MaxBattleSlots);

    /// <summary>契灵页 3 个战斗契灵槽位及其契约盘节点 / 已安装命运（宿命）状态；变化后调用 <see cref="NotifyPactSpiritLoadoutChanged"/>。</summary>
    public PactSpiritLoadout PactSpiritLoadout => _pactSpiritLoadout;

    /// <summary>契灵 / 契约盘节点 / 宿命变化后通知外部（如「计算」页）刷新。</summary>
    public void NotifyPactSpiritLoadoutChanged()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(PactSpiritLoadout)));

    // ==================== 异度棱镜（天赋页） ====================

    private readonly PrismLoadout _prisms = new();

    /// <summary>角色携带的异度棱镜 / 逆像（各最多 1 件）及其校准与安装状态，与天赋页加点共享同一实例。</summary>
    public PrismLoadout Prisms => _prisms;

    /// <summary>异度棱镜选择 / 校准 / 安装 / 移除后通知外部刷新。</summary>
    public void NotifyPrismsChanged()
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Prisms)));

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
}
