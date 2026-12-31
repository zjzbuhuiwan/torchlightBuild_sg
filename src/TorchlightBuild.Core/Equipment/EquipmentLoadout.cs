using System.Collections.ObjectModel;

namespace TorchlightBuild.Core.Equipment;

/// <summary>
/// 装备实例上已选择的一条词缀：<see cref="Affix"/>（词缀族）+ 当前选中的 T 阶 <see cref="Tier"/> + 各数值区间的 roll 值。
/// 对象不可变：修改 roll 值通过 <see cref="WithRollValues"/> 生成新实例，保证草稿副本与已保存实例互不影响。
/// </summary>
public sealed class EquipmentAffixChoice
{
    private readonly double[] _rollValues;

    /// <param name="affix">词缀定义。</param>
    /// <param name="tier">选定的 T 阶。</param>
    /// <param name="rollValues">各数值区间选定的 roll 值；未给出或缺位的区间默认取上限（满值 Max），越界自动钳制到 [Min, Max]。</param>
    public EquipmentAffixChoice(EquipmentAffixDefinition affix, EquipmentAffixTier tier, IReadOnlyList<double>? rollValues = null)
    {
        ArgumentNullException.ThrowIfNull(affix);
        ArgumentNullException.ThrowIfNull(tier);
        if (!affix.Tiers.Contains(tier))
        {
            throw new ArgumentException($"T 阶 {tier.TierLabel} 不属于词缀 {affix.Id}。", nameof(tier));
        }

        Affix = affix;
        Tier = tier;
        _rollValues = new double[tier.Ranges.Count];
        for (int i = 0; i < tier.Ranges.Count; i++)
        {
            EquipmentAffixRange range = tier.Ranges[i];
            double value = rollValues is not null && i < rollValues.Count ? rollValues[i] : range.Max;
            _rollValues[i] = double.IsNaN(value) || double.IsInfinity(value)
                ? range.Max
                : Math.Clamp(value, range.Min, range.Max);
        }
    }

    public EquipmentAffixDefinition Affix { get; }

    public EquipmentAffixTier Tier { get; }

    public string TierLabel => Tier.TierLabel;

    /// <summary>原始区间模板文本（如 <c>+(23-25)% 生命返还</c>）；按 roll 渲染后的文本请用 <see cref="DisplayText"/>。</summary>
    public string Text => Tier.Text;

    private string? _displayText;

    /// <summary>按当前所选 roll 值渲染后的展示文本（如 roll=24 → <c>+24% 生命返还</c>）。实例不可变，渲染结果缓存复用。</summary>
    public string DisplayText => _displayText ??= Tier.TextForValues(_rollValues);

    /// <summary>各数值区间当前选定的 roll 值（长度等于 <c>Tier.Ranges.Count</c>，固定值区间为其固定值）。</summary>
    public IReadOnlyList<double> RollValues => Array.AsReadOnly(_rollValues);

    /// <summary>当前词缀 T 阶是否含可选 roll 的波动数值区间。</summary>
    public bool HasRollRange => Tier.HasRange;

    /// <summary>生成同一词缀同一 T 阶、替换 roll 值后的新选择实例。</summary>
    public EquipmentAffixChoice WithRollValues(IReadOnlyList<double>? rollValues)
        => new(Affix, Tier, rollValues);

    /// <summary>切换到同一词缀的另一 T 阶：各区间 roll 比例保持不变（新档位默认取对应比例值）。</summary>
    public EquipmentAffixChoice WithTier(EquipmentAffixTier newTier)
    {
        ArgumentNullException.ThrowIfNull(newTier);
        var values = new double[newTier.Ranges.Count];
        for (int i = 0; i < values.Length; i++)
        {
            double ratio = i < Tier.Ranges.Count ? Tier.Ranges[i].RatioForValue(_rollValues[i]) : 1.0;
            values[i] = newTier.Ranges[i].ValueAt(ratio);
        }

        return new EquipmentAffixChoice(Affix, newTier, values);
    }

    public EquipmentAffixCategory Category => Affix.Category;

    public override string ToString() => $"{TierLabel} {DisplayText.Replace('\n', ' ')}";
}

/// <summary>
/// 一件装备实例（草稿或已加入装备库 / 已穿戴）：由具体装备基底 <see cref="Base"/>（如 寂夜破空之爪）、
/// 所属装备类型 <see cref="Definition"/>（如 爪）与词缀库 <see cref="AffixSet"/> 构成。
/// <para>
/// 装备构成：固有词条（跟随基底，只读）+ 基础词条（仅珍品最多 2 条，非珍品不可选，见 <see cref="MaxBaseAffixCount"/>，可空可换可清）
/// + 3 个前缀槽 + 3 个后缀槽。物品等级 100 为珍品装备：<see cref="DefaultDisplayName"/> 带「（珍品）」，仅珍品可选至臻词缀并拥有 2 个基础词条槽位。
/// 每件装备可设置自定义备注名（<see cref="SetRemarkName"/>）：设置后 <see cref="DisplayName"/> 优先显示备注名，否则显示 <see cref="DefaultDisplayName"/>。
/// 保存限制：至臻词缀最多 <see cref="MaxPinnacleCount"/> 条、进阶词缀最多 <see cref="MaxAdvancedCount"/> 条，
/// 且同一词缀（同词缀族或同文本模板，跨基础词条 / 前缀 / 后缀池同样算重复）最多选择 1 次（固有词条由基底固定，不参与去重）。
/// 违反规则时 <see cref="CanSave"/> 为 <c>false</c>，不允许保存装备。
/// </para>
/// </summary>
public sealed class EquipmentInstance
{
    /// <summary>每件装备的前缀 / 后缀槽位数量。</summary>
    public const int CraftedSlotCount = 3;

    /// <summary>基础词条槽位数量（最多 2 条）。</summary>
    public const int BaseAffixSlotCount = 2;

    /// <summary>至臻词缀与进阶词缀各自允许的最大条数。</summary>
    public const int MaxPinnacleCount = 2;
    public const int MaxAdvancedCount = 2;

    /// <summary>物品等级下限、默认与上限；物品等级 100 即为珍品装备（Priceless）。</summary>
    public const int MinItemLevel = 1;
    public const int DefaultItemLevel = 100;
    public const int MaxItemLevel = 100;
    public const int PricelessItemLevel = 100;

    /// <summary>非珍品装备允许的最大基础词条条数（只有珍品装备才能选择基础词条，共 2 条）。</summary>
    public const int NonPricelessMaxBaseAffixCount = 0;

    /// <summary>备注名最大长度（字符）。</summary>
    public const int MaxRemarkNameLength = 20;

    private readonly EquipmentAffixChoice?[] _baseAffixes = new EquipmentAffixChoice?[BaseAffixSlotCount];
    private readonly EquipmentAffixChoice?[] _prefixes = new EquipmentAffixChoice?[CraftedSlotCount];
    private readonly EquipmentAffixChoice?[] _suffixes = new EquipmentAffixChoice?[CraftedSlotCount];
    private readonly List<string> _legendaryEntryTiers = new();
    private readonly List<double[]?> _legendaryEntryRollValues = new();
    private readonly List<int> _legendaryEntryChoices = new();
    private string? _remarkName;

    public EquipmentInstance(
        string instanceId,
        EquipmentDefinition definition,
        EquipmentAffixSet? affixSet = null,
        int itemLevel = DefaultItemLevel,
        EquipmentBaseDefinition? baseDefinition = null,
        EquipmentRarity rarity = EquipmentRarity.Crafted,
        LegendaryEquipmentDefinition? legendary = null,
        string legendaryTier = LegendaryAffixTier.NormalTier,
        VoraxLimbDefinition? voraxLimb = null,
        LegendaryEquipmentDefinition? stitchedLegendary = null,
        string stitchedLegendaryTier = LegendaryAffixTier.NormalTier)
    {
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            throw new ArgumentException("装备实例 id 不能为空。", nameof(instanceId));
        }

        ValidateItemLevel(itemLevel);
        ArgumentNullException.ThrowIfNull(definition);

        if (voraxLimb is not null && !string.Equals(definition.Id, voraxLimb.Id, StringComparison.Ordinal))
        {
            throw new ArgumentException($"渴瘾肢体 {voraxLimb.Name} 的定义 id 应为 {voraxLimb.Id}，实际 {definition.Id}。", nameof(voraxLimb));
        }

        EquipmentBaseDefinition resolvedBase = voraxLimb is not null
            ? VoraxDatabase.Default.BaseOf(voraxLimb.Id)
            : baseDefinition
                ?? EquipmentBaseDatabase.Default.ByTypeId(definition.Id).FirstOrDefault()
                ?? throw new InvalidOperationException($"装备类型 {definition.Name}（{definition.Id}）没有可用的具体装备基底。");
        if (!string.Equals(resolvedBase.TypeId, definition.Id, StringComparison.Ordinal))
        {
            throw new ArgumentException($"基底 {resolvedBase.Name} 属于类型 {resolvedBase.TypeId}，不能用于类型 {definition.Id}。", nameof(baseDefinition));
        }

        if (legendary is not null && !string.Equals(legendary.TypeId, definition.Id, StringComparison.Ordinal))
        {
            throw new ArgumentException($"传奇装备 {legendary.Name} 属于类型 {legendary.TypeId}，不能用于类型 {definition.Id}。", nameof(legendary));
        }

        string normalizedTier = (legendaryTier ?? string.Empty).Trim();
        if (legendary is not null
            && !string.Equals(normalizedTier, LegendaryAffixTier.NormalTier, StringComparison.Ordinal)
            && !string.Equals(normalizedTier, LegendaryAffixTier.CorrodedTier, StringComparison.Ordinal))
        {
            throw new ArgumentException($"传奇装备词缀等级只能是 {LegendaryAffixTier.NormalTier}（T1）或 {LegendaryAffixTier.CorrodedTier}（T0），实际「{legendaryTier}」。", nameof(legendaryTier));
        }

        string normalizedStitchTier = (stitchedLegendaryTier ?? string.Empty).Trim();
        ValidateStitchedLegendary(voraxLimb, stitchedLegendary, normalizedStitchTier);

        InstanceId = instanceId;
        Definition = definition;
        Base = resolvedBase;
        Legendary = legendary;
        if (legendary is not null)
        {
            foreach (LegendaryEquipmentEntry entry in legendary.Entries)
            {
                bool selectableTier = entry.Affix is not null || entry.HasChoiceOptions;
                _legendaryEntryTiers.Add(selectableTier ? normalizedTier : string.Empty);
                LegendaryAffixDefinition? initialAffix = entry.Affix ?? (entry.HasChoiceOptions ? entry.ChoiceOptions[0] : null);
                _legendaryEntryRollValues.Add(initialAffix is { } affix
                    ? DefaultRollValues(affix.FindTier(normalizedTier) ?? affix.T1)
                    : null);
                _legendaryEntryChoices.Add(entry.HasChoiceOptions ? 0 : -1);
            }
        }

        VoraxLimb = voraxLimb;
        StitchedLegendary = stitchedLegendary;
        StitchedLegendaryTier = stitchedLegendary is not null ? normalizedStitchTier : string.Empty;
        ItemLevel = legendary is not null ? Math.Clamp(legendary.RequiredLevel, MinItemLevel, MaxItemLevel) : itemLevel;
        Rarity = legendary is not null ? EquipmentRarity.Legendary
            : voraxLimb is not null ? EquipmentRarity.Vorax
            : rarity;
        AffixSet = voraxLimb is not null
            ? VoraxDatabase.Default.AffixSetOf(voraxLimb.Id)
                ?? throw new InvalidOperationException($"渴瘾肢体 {voraxLimb.Name} 没有专属词缀库。")
            : affixSet ?? EquipmentAffixDatabase.Default.Find(definition.Id);
    }

    /// <summary>实例唯一 id（由 <see cref="EquipmentLoadout"/> 按序号生成，如 <c>e1</c>、<c>e2</c>；未保存草稿为临时 id）。</summary>
    public string InstanceId { get; }

    // SG 的传奇使用占位底材。往返导出时保留此实例导入时的真实底材标识。
    internal string? ImportedLegendaryBaseId { get; set; }

    /// <summary>所属装备类型（如 爪 / 力量头部），决定词缀库与可装备槽位。</summary>
    public EquipmentDefinition Definition { get; }

    /// <summary>具体装备基底（如 寂夜破空之爪、猎龙者利爪），决定固有词条。</summary>
    public EquipmentBaseDefinition Base { get; }

    /// <summary>来源传奇装备定义（非 <c>null</c> 时表示传奇装备，词缀数量固定、每条词缀阶级可独立在 T1 / T0 间切换）。</summary>
    public LegendaryEquipmentDefinition? Legendary { get; }

    /// <summary>是否传奇装备（固定词缀数量，暗金色）。</summary>
    public bool IsLegendary => Legendary is not null;

    /// <summary>
    /// 传奇装备词缀等级统一值：全部真实词缀同为 T1 或同为 T0 时返回 <c>1</c> / <c>0</c>；混合档位时返回空串（非传奇装备为 <c>1</c>）。
    /// </summary>
    public string LegendaryTier => Legendary is null ? LegendaryAffixTier.NormalTier : UniformLegendaryTier() ?? string.Empty;

    /// <summary>传奇装备词缀等级徽标：统一档位时为 <c>T1</c> / <c>T0</c>，混合档位时为 <c>混合档位</c>；打造装备为空。</summary>
    public string LegendaryTierLabel => Legendary is null
        ? string.Empty
        : UniformLegendaryTier() is { } uniform ? "T" + uniform : "混合档位";

    /// <summary>传奇装备档位分布摘要：统一档位为 <c>T1</c> / <c>T0</c>，混合档位为 <c>T1×n / T0×m</c>（只统计真实词缀）。</summary>
    public string LegendaryTierSummary
    {
        get
        {
            if (Legendary is null)
            {
                return string.Empty;
            }

            if (UniformLegendaryTier() is { } uniform)
            {
                return "T" + uniform;
            }

            int n1 = 0, n0 = 0;
            for (int i = 0; i < Legendary.Entries.Count; i++)
            {
                if (Legendary.Entries[i].Affix is null && !Legendary.Entries[i].HasChoiceOptions)
                {
                    continue;
                }

                if (_legendaryEntryTiers[i] == LegendaryAffixTier.NormalTier)
                {
                    n1++;
                }
                else
                {
                    n0++;
                }
            }

            return $"T1×{n1} / T0×{n0}";
        }
    }

    /// <summary>获取第 <paramref name="entryIndex"/> 个词条位的档位（真实词缀为 <c>1</c> 或 <c>0</c>，占位文本或非传奇返回空串）。</summary>
    public string LegendaryEntryTierAt(int entryIndex)
    {
        if (Legendary is null || entryIndex < 0 || entryIndex >= _legendaryEntryTiers.Count)
        {
            return string.Empty;
        }

        return _legendaryEntryTiers[entryIndex];
    }

    /// <summary>获取第 <paramref name="entryIndex"/> 个词条位的档位徽标（<c>T1</c> / <c>T0</c>；占位文本或打造装备为空串）。</summary>
    public string LegendaryEntryTierLabelAt(int entryIndex)
        => LegendaryEntryTierAt(entryIndex) is { Length: > 0 } tier ? "T" + tier : string.Empty;

    /// <summary>单独设置第 <paramref name="entryIndex"/> 个词条位的词缀档位（<c>1</c> = T1 普通 / <c>0</c> = T0 侵蚀）；纯占位文本或非法参数返回 <c>false</c>。切换档位后该词条 roll 值重置为新档位满值。</summary>
    public bool SetLegendaryEntryTier(int entryIndex, string tier)
    {
        string normalized = (tier ?? string.Empty).Trim();
        if (Legendary is null
            || entryIndex < 0
            || entryIndex >= Legendary.Entries.Count
            || ResolveLegendaryEntryAffix(entryIndex) is not { } affix
            || (normalized != LegendaryAffixTier.NormalTier && normalized != LegendaryAffixTier.CorrodedTier))
        {
            return false;
        }

        if (!string.Equals(_legendaryEntryTiers[entryIndex], normalized, StringComparison.Ordinal))
        {
            _legendaryEntryTiers[entryIndex] = normalized;
            _legendaryEntryRollValues[entryIndex] = DefaultRollValues(affix.FindTier(normalized) ?? affix.T1);
            _legendaryAffixLinesCache = null;
        }

        return true;
    }

    /// <summary>带候选池的占位词条当前选中的候选下标；非候选池词条返回 <c>-1</c>。</summary>
    public int LegendaryEntryChoiceIndexAt(int entryIndex)
        => Legendary is not null && entryIndex >= 0 && entryIndex < _legendaryEntryChoices.Count
            ? _legendaryEntryChoices[entryIndex]
            : -1;

    /// <summary>带候选池的占位词条当前选中候选词缀的 T1 modifierId（供导出持久化）；非候选池词条返回 <c>null</c>。</summary>
    public string? LegendaryEntryChoiceModifierIdAt(int entryIndex)
    {
        LegendaryAffixDefinition? affix = ResolveLegendaryEntryAffix(entryIndex);
        return Legendary is not null
            && entryIndex >= 0
            && entryIndex < Legendary.Entries.Count
            && Legendary.Entries[entryIndex].Affix is null
            && Legendary.Entries[entryIndex].HasChoiceOptions
            && affix is not null
            ? affix.T1.ModifierId
            : null;
    }

    /// <summary>设置带候选池的占位词条所选中的候选词缀（如独行者之靴 4 种精密光环之一）；切换后该词条数值 roll 重置为新候选当前档位的满值。</summary>
    public bool SetLegendaryEntryChoice(int entryIndex, int choiceIndex)
    {
        if (Legendary is null
            || entryIndex < 0
            || entryIndex >= Legendary.Entries.Count
            || !Legendary.Entries[entryIndex].HasChoiceOptions
            || choiceIndex < 0
            || choiceIndex >= Legendary.Entries[entryIndex].ChoiceOptions.Count)
        {
            return false;
        }

        _legendaryEntryChoices[entryIndex] = choiceIndex;
        LegendaryAffixDefinition affix = Legendary.Entries[entryIndex].ChoiceOptions[choiceIndex];
        _legendaryEntryRollValues[entryIndex] = DefaultRollValues(affix.FindTier(LegendaryEntryTierAt(entryIndex)) ?? affix.T1);
        _legendaryAffixLinesCache = null;
        return true;
    }

    private LegendaryAffixDefinition? ResolveLegendaryEntryAffix(int entryIndex)
    {
        if (Legendary is null || entryIndex < 0 || entryIndex >= Legendary.Entries.Count)
        {
            return null;
        }

        LegendaryEquipmentEntry entry = Legendary.Entries[entryIndex];
        if (entry.Affix is not null)
        {
            return entry.Affix;
        }

        if (entry.HasChoiceOptions && entryIndex < _legendaryEntryChoices.Count)
        {
            int idx = _legendaryEntryChoices[entryIndex];
            if (idx >= 0 && idx < entry.ChoiceOptions.Count)
            {
                return entry.ChoiceOptions[idx];
            }
        }

        return null;
    }

    /// <summary>获取第 <paramref name="entryIndex"/> 个词条位当前档位各数值项的 roll 值（与档位 <c>Ranges</c> 下标对齐；固定值项为其固定值）。占位文本或越界返回空列表。</summary>
    public IReadOnlyList<double> LegendaryEntryRollValuesAt(int entryIndex)
    {
        if (Legendary is null
            || entryIndex < 0
            || entryIndex >= _legendaryEntryRollValues.Count
            || _legendaryEntryRollValues[entryIndex] is not { } values)
        {
            return Array.Empty<double>();
        }

        return Array.AsReadOnly(values);
    }

    /// <summary>设置传奇装备单个波动数值区间的 roll 值（自动钳制并对齐到该区间可选 roll 列表中的值）；非波动区间 / 占位文本 / 非法下标返回 <c>false</c>。</summary>
    public bool SetLegendaryEntryRoll(int entryIndex, int rangeIndex, double value)
    {
        if (Legendary is null
            || entryIndex < 0
            || entryIndex >= Legendary.Entries.Count
            || ResolveLegendaryEntryAffix(entryIndex) is not { } affix
            || _legendaryEntryRollValues[entryIndex] is not { } current
            || double.IsNaN(value)
            || double.IsInfinity(value))
        {
            return false;
        }

        LegendaryAffixTier tier = affix.FindTier(LegendaryEntryTierAt(entryIndex)) ?? affix.T1;
        if (rangeIndex < 0 || rangeIndex >= tier.Ranges.Count || !tier.Ranges[rangeIndex].HasRange)
        {
            return false;
        }

        current[rangeIndex] = SnapRollValue(tier.Ranges[rangeIndex], value);
        _legendaryAffixLinesCache = null;
        return true;
    }

    /// <summary>整体设置传奇装备某条词缀的 roll 值（按当前档位数值项下标对齐；缺位 / 越界取默认满值并吸附到可选 roll 值）；非传奇或占位文本返回 <c>false</c>。</summary>
    public bool SetLegendaryEntryRollValues(int entryIndex, IReadOnlyList<double>? rollValues)
    {
        if (Legendary is null
            || entryIndex < 0
            || entryIndex >= Legendary.Entries.Count
            || ResolveLegendaryEntryAffix(entryIndex) is not { } affix
            || _legendaryEntryRollValues[entryIndex] is not { } current)
        {
            return false;
        }

        LegendaryAffixTier tier = affix.FindTier(LegendaryEntryTierAt(entryIndex)) ?? affix.T1;
        for (int i = 0; i < tier.Ranges.Count; i++)
        {
            EquipmentAffixRange range = tier.Ranges[i];
            double raw = rollValues is not null && i < rollValues.Count ? rollValues[i] : range.Max;
            current[i] = SnapRollValue(range, raw);
        }

        _legendaryAffixLinesCache = null;
        return true;
    }

    private static double[] DefaultRollValues(LegendaryAffixTier tier)
        => tier.Ranges.Select(r => r.Max).ToArray();

    private static double SnapRollValue(EquipmentAffixRange range, double raw)
    {
        if (!range.HasRange || double.IsNaN(raw) || double.IsInfinity(raw))
        {
            return range.Max;
        }

        double clamped = Math.Clamp(raw, range.Min, range.Max);
        IReadOnlyList<double> options = range.RollValues();
        if (options.Count == 0)
        {
            return clamped;
        }

        double best = options[0];
        double bestDistance = Math.Abs(best - clamped);
        for (int i = 1; i < options.Count; i++)
        {
            double distance = Math.Abs(options[i] - clamped);
            if (distance < bestDistance - 1e-9)
            {
                best = options[i];
                bestDistance = distance;
            }
        }

        return best;
    }

    private string? UniformLegendaryTier()
    {
        if (Legendary is null)
        {
            return null;
        }

        string? common = null;
        for (int i = 0; i < Legendary.Entries.Count; i++)
        {
            if (Legendary.Entries[i].Affix is null && !Legendary.Entries[i].HasChoiceOptions)
            {
                continue;
            }

            string tier = _legendaryEntryTiers[i];
            if (common is null)
            {
                common = tier;
            }
            else if (!string.Equals(common, tier, StringComparison.Ordinal))
            {
                return null;
            }
        }

        return common ?? LegendaryAffixTier.NormalTier;
    }

    private string[]? _legendaryAffixLinesCache;

    /// <summary>传奇装备按页面顺序展示的词缀行（各真实词缀取自身所选 T1 / T0 档并按所选 roll 值渲染文本；带候选池的占位词条渲染所选候选词缀并按数值 roll 渲染，其余占位文本原样保留）；打造装备为空。结果按实例缓存，修改档位/roll/光环候选时失效。</summary>
    public IReadOnlyList<string> LegendaryAffixLines
    {
        get
        {
            if (Legendary is null)
            {
                return Array.Empty<string>();
            }

            if (_legendaryAffixLinesCache is { } cached)
            {
                return cached;
            }

            var lines = new string[Legendary.Entries.Count];
            for (int i = 0; i < Legendary.Entries.Count; i++)
            {
                LegendaryEquipmentEntry e = Legendary.Entries[i];
                if (ResolveLegendaryEntryAffix(i) is { } affix)
                {
                    LegendaryAffixTier tier = affix.FindTier(_legendaryEntryTiers[i]) ?? affix.T1;
                    lines[i] = tier.TextForValues(_legendaryEntryRollValues[i]);
                }
                else
                {
                    lines[i] = e.Placeholder!;
                }
            }

            _legendaryAffixLinesCache = lines;
            return lines;
        }
    }

    /// <summary>渴瘾肢体定义（非 <c>null</c> 时表示渴瘾装备，使用独立词缀库，名称红色，最多同时穿戴 1 件）。</summary>
    public VoraxLimbDefinition? VoraxLimb { get; }

    /// <summary>是否渴瘾装备。</summary>
    public bool IsVorax => VoraxLimb is not null;

    /// <summary>已选的缝合传奇装备（仅渴瘾装备可选一件；其真实词缀可加入前 / 后缀槽）。</summary>
    public LegendaryEquipmentDefinition? StitchedLegendary { get; private set; }

    /// <summary>缝合传奇装备所选词缀等级：<c>1</c>（T1 普通档）/ <c>0</c>（T0 侵蚀档）；未选为空字符串。</summary>
    public string StitchedLegendaryTier { get; private set; }

    /// <summary>缝合传奇装备词缀等级徽标（<c>T1</c> / <c>T0</c>）；未选为空。</summary>
    public string StitchedLegendaryTierLabel => StitchedLegendary is null ? string.Empty : "T" + StitchedLegendaryTier;

    /// <summary>缝合传奇装备中的真实词缀（占位文本不可选入槽位）。</summary>
    public IReadOnlyList<LegendaryAffixDefinition> StitchedLegendaryAffixes => StitchedLegendary?.Affixes
        ?? Array.Empty<LegendaryAffixDefinition>();

    /// <summary>装备品质：打造装备默认 <see cref="EquipmentRarity.Crafted"/>（粉色），传奇装备 <see cref="EquipmentRarity.Legendary"/>（暗金色），渴瘾装备 <see cref="EquipmentRarity.Vorax"/>（红色）。</summary>
    public EquipmentRarity Rarity { get; private set; }

    /// <summary>设置装备品质（影响名称颜色展示）。</summary>
    public void SetRarity(EquipmentRarity rarity) => Rarity = rarity;

    /// <summary>跟随基底的固有词条（只读，不可更换或清空）；传奇装备不继承基底固有词条，词缀由 <see cref="LegendaryAffixLines"/> 固定提供。</summary>
    public IReadOnlyList<EquipmentInherentAffix> InherentAffixes => Legendary is not null
        ? Array.Empty<EquipmentInherentAffix>()
        : Base.InherentAffixes;

    /// <summary>武器 / 装备物品等级（默认 100，范围 1 ~ 100）；传奇装备取该装备的需求等级（1 ~ 66），决定前后缀可选的 T 阶与珍品属性。</summary>
    public int ItemLevel { get; private set; }

    /// <summary>是否珍品装备（物品等级达到 100）：名称后带「（珍品）」，可选至臻词缀，并有 2 条基础词条槽位。</summary>
    public bool IsPriceless => ItemLevel == PricelessItemLevel;

    /// <summary>原始显示名（不含备注名）：传奇装备为传奇名；打造装备中物品等级 100（珍品）为「基底名（珍品）」，其余为「基底名」。</summary>
    public string DefaultDisplayName => Legendary is not null
        ? Legendary.Name
        : IsPriceless ? $"{Base.Name}（珍品）" : Base.Name;

    /// <summary>用户自定义的备注名（已去除首尾空白；未设置为 <c>null</c>）。</summary>
    public string? RemarkName => _remarkName;

    /// <summary>是否设置了备注名。</summary>
    public bool HasRemarkName => !string.IsNullOrEmpty(_remarkName);

    /// <summary>装备显示名：优先显示备注名（若已设置），否则显示 <see cref="DefaultDisplayName"/>。</summary>
    public string DisplayName => HasRemarkName ? _remarkName! : DefaultDisplayName;

    /// <summary>
    /// 设置备注名：去除首尾空白，空字符串 / <c>null</c> 表示清除备注（恢复显示原名）；
    /// 超过 <see cref="MaxRemarkNameLength"/> 个字符或包含换行 / 控制字符时抛 <see cref="ArgumentException"/>。
    /// </summary>
    public void SetRemarkName(string? remarkName)
    {
        string trimmed = (remarkName ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            _remarkName = null;
            return;
        }

        if (trimmed.Length > MaxRemarkNameLength)
        {
            throw new ArgumentException($"备注名最多 {MaxRemarkNameLength} 个字符，实际 {trimmed.Length} 个。", nameof(remarkName));
        }

        foreach (char ch in trimmed)
        {
            if (char.IsControl(ch))
            {
                throw new ArgumentException("备注名不能包含换行或其他控制字符。", nameof(remarkName));
            }
        }

        _remarkName = trimmed;
    }

    /// <summary>当前物品等级允许的基础词条槽位数（珍品 2 条，非珍品 1 条）。</summary>
    public int MaxBaseAffixCount => MaxBaseAffixCountForItemLevel(ItemLevel);

    /// <summary>指定物品等级允许的基础词条条数上限（100 为 2，其余为 1）。</summary>
    public static int MaxBaseAffixCountForItemLevel(int itemLevel)
        => itemLevel >= PricelessItemLevel ? BaseAffixSlotCount : NonPricelessMaxBaseAffixCount;

    /// <summary>指定物品等级是否允许选择至臻词缀（仅物品等级 100 珍品装备可选）。</summary>
    public static bool IsPinnacleAllowedForItemLevel(int itemLevel)
        => itemLevel >= PricelessItemLevel;

    /// <summary>该装备类型对应的词缀库（前缀 / 后缀 / 基础词缀池）。</summary>
    public EquipmentAffixSet? AffixSet { get; }

    /// <summary>基础词条槽（固定 2 格，空槽为 <c>null</c>，合计 0 ~ 2 条）。</summary>
    public IReadOnlyList<EquipmentAffixChoice?> BaseAffixes => Array.AsReadOnly(_baseAffixes);

    /// <summary>第 1 条基础词条（兼容旧代码；等价于 <c>BaseAffixes[0]</c>）。</summary>
    public EquipmentAffixChoice? BaseAffix => _baseAffixes[0];

    /// <summary>已放入的基础词条数（0 ~ 2）。</summary>
    public int BaseAffixCount => _baseAffixes.Count(c => c is not null);

    /// <summary>3 个前缀槽（长度恒为 3，空槽为 <c>null</c>）。</summary>
    public IReadOnlyList<EquipmentAffixChoice?> Prefixes => Array.AsReadOnly(_prefixes);

    /// <summary>3 个后缀槽（长度恒为 3，空槽为 <c>null</c>）。</summary>
    public IReadOnlyList<EquipmentAffixChoice?> Suffixes => Array.AsReadOnly(_suffixes);

    /// <summary>已放入的前缀条数（0 ~ 3）。</summary>
    public int PrefixCount => _prefixes.Count(c => c is not null);

    /// <summary>已放入的后缀条数（0 ~ 3）。</summary>
    public int SuffixCount => _suffixes.Count(c => c is not null);

    /// <summary>已选中的至臻词缀条数（统计前缀 + 后缀）。</summary>
    public int PinnacleCount => _prefixes.Concat(_suffixes).Count(c => c?.Affix.Library == EquipmentAffixLibraryKind.Pinnacle);

    /// <summary>已选中的进阶词缀条数（统计前缀 + 后缀）。</summary>
    public int AdvancedCount => _prefixes.Concat(_suffixes).Count(c => c?.Affix.Library == EquipmentAffixLibraryKind.Advanced);

    /// <summary>是否满足保存条件（至臻 ≤ 2、进阶 ≤ 2，且无重复词缀）。</summary>
    public bool CanSave => ValidateCraftLimits().Count == 0;

    /// <summary>返回当前装备构成违反的保存规则说明；空列表表示可以保存。</summary>
    public IReadOnlyList<string> ValidateCraftLimits()
    {
        var errors = new List<string>();
        if (PinnacleCount > MaxPinnacleCount)
        {
            errors.Add($"至臻词缀最多 {MaxPinnacleCount} 条，当前已选 {PinnacleCount} 条");
        }

        if (AdvancedCount > MaxAdvancedCount)
        {
            errors.Add($"进阶词缀最多 {MaxAdvancedCount} 条，当前已选 {AdvancedCount} 条");
        }

        if (!IsPriceless && PinnacleCount > 0)
        {
            errors.Add($"只有物品等级 {PricelessItemLevel} 的珍品装备可以选择至臻词缀，当前物品等级 {ItemLevel}");
        }

        if (BaseAffixCount > MaxBaseAffixCount)
        {
            errors.Add($"非珍品装备（物品等级 {ItemLevel}）不可选择基础词条，当前已选 {BaseAffixCount} 条（物品等级达到 {PricelessItemLevel} 珍品后开放 2 条）");
        }

        var occupied = AllCraftSlots().Where(s => s.Choice is not null).ToList();
        var reported = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 1; i < occupied.Count; i++)
        {
            for (int j = 0; j < i; j++)
            {
                EquipmentAffixDefinition currentAffix = occupied[i].Choice!.Affix;
                EquipmentAffixDefinition earlierAffix = occupied[j].Choice!.Affix;
                if (IsSameAffix(currentAffix, earlierAffix))
                {
                    string key = currentAffix.Template;
                    if (reported.Add(key))
                    {
                        errors.Add($"同一词缀不能选择两条：「{ShortLabel(currentAffix)}」已在{occupied[j].Label}，不能再放入{occupied[i].Label}");
                    }

                    break;
                }
            }
        }

        return errors;
    }

    /// <summary>判断两条词缀是否视为同一条词缀：同词缀族（Id 相同，含不同 T 阶）或同文本模板（跨基础 / 前 / 后缀池）。</summary>
    public static bool IsSameAffix(EquipmentAffixDefinition a, EquipmentAffixDefinition b)
        => ReferenceEquals(a, b)
           || string.Equals(a.Id, b.Id, StringComparison.Ordinal)
           || string.Equals(a.Template, b.Template, StringComparison.Ordinal);

    /// <summary>
    /// 查找指定词缀已被其他槽位占用的槽位名称（如「前缀 1」「基础词条 2」）；未被其他槽位占用返回 <c>null</c>。
    /// 排除 <paramref name="excludeCategory"/> + <paramref name="excludeSlotIndex"/> 指定的当前编辑槽位自身（允许原槽位换档或重选）。
    /// </summary>
    public string? FindAffixOccupiedSlotLabel(
        EquipmentAffixDefinition? affix,
        EquipmentAffixCategory excludeCategory,
        int excludeSlotIndex)
    {
        if (affix is null)
        {
            return null;
        }

        foreach ((string label, EquipmentAffixCategory category, int index, EquipmentAffixChoice? choice) in AllCraftSlots())
        {
            if (category == excludeCategory && index == excludeSlotIndex)
            {
                continue;
            }

            if (choice is not null && IsSameAffix(choice.Affix, affix))
            {
                return label;
            }
        }

        return null;
    }

    /// <summary>指定词缀是否已被其他槽位选用（同一装备不能重复选择两条相同词缀）。</summary>
    public bool IsAffixSelectedElsewhere(EquipmentAffixDefinition? affix, EquipmentAffixCategory excludeCategory, int excludeSlotIndex)
        => FindAffixOccupiedSlotLabel(affix, excludeCategory, excludeSlotIndex) is not null;

    /// <summary>设置指定基础词条槽（0 ~ 1）的词缀（必须来自该装备词缀库的 <c>BaseAffixes</c>、未被其他槽位选用，且槽位对当前物品等级已解锁），可指定各区间 roll 值。</summary>
    public bool SetBaseAffix(int slotIndex, EquipmentAffixDefinition affix, IReadOnlyList<double>? rollValues = null)
    {
        if (slotIndex < 0 || slotIndex >= MaxBaseAffixCount || !IsInPool(affix, EquipmentAffixCategory.Base)
            || IsAffixSelectedElsewhere(affix, EquipmentAffixCategory.Base, slotIndex))
        {
            return false;
        }

        _baseAffixes[slotIndex] = new EquipmentAffixChoice(affix, affix.BestTier, rollValues);
        return true;
    }

    /// <summary>设置第 1 个基础词条槽（兼容旧调用；建议用 <see cref="SetBaseAffix(int, EquipmentAffixDefinition, IReadOnlyList{double})"/> 指定槽位）。</summary>
    public bool SetBaseAffix(EquipmentAffixDefinition affix) => SetBaseAffix(0, affix);

    /// <summary>清空指定基础词条槽（0 ~ 1）。</summary>
    public bool ClearBaseAffix(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= BaseAffixSlotCount)
        {
            return false;
        }

        _baseAffixes[slotIndex] = null;
        return true;
    }

    /// <summary>
    /// 调整装备物品等级（1 ~ 100），并收敛已选词缀：
    /// 当前 T 阶在新等级仍可用则保留；不可用则改取该新等级下的默认档；该词缀在新等级完全不可出则清空该槽。
    /// 物品等级降到 100 以下（不再是珍品）时：清空全部至臻词缀与全部基础词条。
    /// </summary>
    public void SetItemLevel(int itemLevel)
    {
        ValidateItemLevel(itemLevel);
        ItemLevel = itemLevel;

        for (int i = 0; i < CraftedSlotCount; i++)
        {
            if (!IsPriceless)
            {
                if (_prefixes[i]?.Affix.IsPinnacle == true)
                {
                    _prefixes[i] = null;
                }

                if (_suffixes[i]?.Affix.IsPinnacle == true)
                {
                    _suffixes[i] = null;
                }
            }

            _prefixes[i] = ClampChoiceToItemLevel(_prefixes[i]);
            _suffixes[i] = ClampChoiceToItemLevel(_suffixes[i]);
        }

        if (!IsPriceless)
        {
            for (int i = 0; i < BaseAffixSlotCount; i++)
            {
                _baseAffixes[i] = null;
            }
        }
    }

    /// <summary>给指定前缀槽（0 ~ 2）放入词缀；默认按当前物品等级取 T1（未解锁 T1 时取当前最高可出档），也可指定已解锁的 <paramref name="tierLabel"/> 与 roll 值。</summary>
    public bool SetPrefix(int slotIndex, EquipmentAffixDefinition affix, string? tierLabel = null, IReadOnlyList<double>? rollValues = null)
        => SetCrafted(_prefixes, slotIndex, affix, EquipmentAffixCategory.Prefix, tierLabel, rollValues);

    /// <summary>给指定后缀槽（0 ~ 2）放入词缀；默认按当前物品等级取 T1（未解锁 T1 时取当前最高可出档），也可指定已解锁的 <paramref name="tierLabel"/> 与 roll 值。</summary>
    public bool SetSuffix(int slotIndex, EquipmentAffixDefinition affix, string? tierLabel = null, IReadOnlyList<double>? rollValues = null)
        => SetCrafted(_suffixes, slotIndex, affix, EquipmentAffixCategory.Suffix, tierLabel, rollValues);

    /// <summary>调整已放入词缀槽（基础 / 前缀 / 后缀）的 roll 值；空槽或数值区间不存在时返回 <c>false</c>。</summary>
    public bool SetRollValues(EquipmentAffixCategory category, int slotIndex, IReadOnlyList<double>? rollValues)
    {
        EquipmentAffixChoice?[]? target = category switch
        {
            EquipmentAffixCategory.Base => _baseAffixes,
            EquipmentAffixCategory.Prefix => _prefixes,
            EquipmentAffixCategory.Suffix => _suffixes,
            _ => null,
        };
        if (target is null || slotIndex < 0 || slotIndex >= target.Length || target[slotIndex] is null)
        {
            return false;
        }

        target[slotIndex] = target[slotIndex]!.WithRollValues(rollValues);
        return true;
    }

    /// <summary>清空指定前缀槽（0 ~ 2）。</summary>
    public bool ClearPrefix(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= CraftedSlotCount)
        {
            return false;
        }

        _prefixes[slotIndex] = null;
        return true;
    }

    /// <summary>清空指定后缀槽（0 ~ 2）。</summary>
    public bool ClearSuffix(int slotIndex)
    {
        if (slotIndex < 0 || slotIndex >= CraftedSlotCount)
        {
            return false;
        }

        _suffixes[slotIndex] = null;
        return true;
    }

    /// <summary>切换已放入前缀的 T 阶。</summary>
    public bool SetPrefixTier(int slotIndex, EquipmentAffixTier tier)
        => SetTier(_prefixes, slotIndex, tier);

    /// <summary>切换已放入后缀的 T 阶。</summary>
    public bool SetSuffixTier(int slotIndex, EquipmentAffixTier tier)
        => SetTier(_suffixes, slotIndex, tier);

    /// <summary>选择 / 更换 / 清空渴瘾装备的缝合传奇装备（必须在可缝合清单内，并指定 T1 普通档或 T0 侵蚀档）；更换时自动清空旧缝合传奇已放入前 / 后缀的词缀。</summary>
    public bool SetStitchedLegendary(LegendaryEquipmentDefinition? legendary, string legendaryTier = LegendaryAffixTier.NormalTier)
    {
        string normalizedTier = (legendaryTier ?? string.Empty).Trim();
        ValidateStitchedLegendary(VoraxLimb, legendary, normalizedTier);
        if (legendary is not null && !IsVorax)
        {
            return false;
        }

        StitchedLegendary = legendary;
        StitchedLegendaryTier = legendary is not null ? normalizedTier : string.Empty;
        for (int i = 0; i < CraftedSlotCount; i++)
        {
            if (_prefixes[i]?.Affix.IsStitchedLegendary == true)
            {
                _prefixes[i] = null;
            }

            if (_suffixes[i]?.Affix.IsStitchedLegendary == true)
            {
                _suffixes[i] = null;
            }
        }

        return true;
    }

    /// <summary>把所选缝合传奇装备的一条词缀放入渴瘾装备前缀槽（0 ~ 2），默认取所选 T1 / T0 档。</summary>
    public bool SetStitchedPrefix(int slotIndex, LegendaryAffixDefinition affix, string? tierLabel = null, IReadOnlyList<double>? rollValues = null)
        => SetStitchedCrafted(_prefixes, slotIndex, affix, EquipmentAffixCategory.Prefix, tierLabel, rollValues);

    /// <summary>把所选缝合传奇装备的一条词缀放入渴瘾装备后缀槽（0 ~ 2），默认取所选 T1 / T0 档。</summary>
    public bool SetStitchedSuffix(int slotIndex, LegendaryAffixDefinition affix, string? tierLabel = null, IReadOnlyList<double>? rollValues = null)
        => SetStitchedCrafted(_suffixes, slotIndex, affix, EquipmentAffixCategory.Suffix, tierLabel, rollValues);

    private static void ValidateStitchedLegendary(
        VoraxLimbDefinition? limb,
        LegendaryEquipmentDefinition? legendary,
        string normalizedTier)
    {
        if (legendary is null)
        {
            return;
        }

        if (limb is null)
        {
            throw new InvalidOperationException("只有渴瘾装备才能选择缝合传奇装备。");
        }

        if (!string.Equals(normalizedTier, LegendaryAffixTier.NormalTier, StringComparison.Ordinal)
            && !string.Equals(normalizedTier, LegendaryAffixTier.CorrodedTier, StringComparison.Ordinal))
        {
            throw new ArgumentException($"缝合传奇词缀等级只能是 {LegendaryAffixTier.NormalTier}（T1）或 {LegendaryAffixTier.CorrodedTier}（T0），实际「{normalizedTier}」。", nameof(normalizedTier));
        }

        if (!VoraxDatabase.Default.IsLegendaryAllowed(limb, legendary))
        {
            throw new ArgumentException($"传奇装备 {legendary.Name} 不在 {limb.Name} 的可缝合清单中（{limb.StitchHint}）。", nameof(legendary));
        }
    }

    private bool SetStitchedCrafted(
        EquipmentAffixChoice?[] target,
        int slotIndex,
        LegendaryAffixDefinition affix,
        EquipmentAffixCategory expectedCategory,
        string? tierLabel,
        IReadOnlyList<double>? rollValues)
    {
        if (!IsVorax || StitchedLegendary is null || affix is null
            || !string.Equals(affix.ItemId, StitchedLegendary.Id, StringComparison.Ordinal)
            || slotIndex < 0 || slotIndex >= CraftedSlotCount)
        {
            return false;
        }

        string tier = tierLabel ?? StitchedLegendaryTier;
        LegendaryAffixTier? legendaryTier = affix.FindTier(tier);
        if (legendaryTier is null)
        {
            return false;
        }

        EquipmentAffixDefinition definition = EquipmentAffixDefinition.ForStitchedLegendary(affix, legendaryTier, expectedCategory);
        if (IsAffixSelectedElsewhere(definition, expectedCategory, slotIndex))
        {
            return false;
        }

        target[slotIndex] = new EquipmentAffixChoice(definition, definition.BestTier, rollValues);
        return true;
    }

    /// <summary>复制一份独立的草稿副本（基底、词缀库、物品等级与全部词缀槽一致，后续修改互不影响）。</summary>
    public EquipmentInstance CreateCopy(string instanceId)
    {
        var copy = new EquipmentInstance(
            instanceId, Definition, AffixSet, ItemLevel, Base, Rarity, Legendary, UniformLegendaryTier() ?? LegendaryAffixTier.NormalTier,
            VoraxLimb, StitchedLegendary, StitchedLegendaryTier);
        copy.CopyCraftFrom(this);
        return copy;
    }

    /// <summary>把另一份同基底装备草稿的词缀与物品等级整体写入当前实例（用于保存草稿时提交）。</summary>
    public void CopyCraftFrom(EquipmentInstance other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (!string.Equals(other.Base.Id, Base.Id, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"草稿基底（{other.Base.Name}）与目标装备基底（{Base.Name}）不一致，不能保存。");
        }

        ValidateItemLevel(other.ItemLevel);
        ItemLevel = other.ItemLevel;
        Rarity = other.Rarity;
        _remarkName = other._remarkName;
        if (IsVorax)
        {
            ValidateStitchedLegendary(VoraxLimb, other.StitchedLegendary, other.StitchedLegendaryTier);
            StitchedLegendary = other.StitchedLegendary;
            StitchedLegendaryTier = other.StitchedLegendaryTier;
        }

        for (int i = 0; i < BaseAffixSlotCount; i++)
        {
            _baseAffixes[i] = other._baseAffixes[i];
        }

        for (int i = 0; i < CraftedSlotCount; i++)
        {
            _prefixes[i] = other._prefixes[i];
            _suffixes[i] = other._suffixes[i];
        }

        if (IsLegendary && other.IsLegendary)
        {
            for (int i = 0; i < _legendaryEntryTiers.Count && i < other._legendaryEntryTiers.Count; i++)
            {
                _legendaryEntryTiers[i] = other._legendaryEntryTiers[i];
            }

            for (int i = 0; i < _legendaryEntryRollValues.Count && i < other._legendaryEntryRollValues.Count; i++)
            {
                _legendaryEntryRollValues[i] = other._legendaryEntryRollValues[i]?.ToArray();
            }

            for (int i = 0; i < _legendaryEntryChoices.Count && i < other._legendaryEntryChoices.Count; i++)
            {
                _legendaryEntryChoices[i] = other._legendaryEntryChoices[i];
            }

            _legendaryAffixLinesCache = null;
        }
    }

    private bool SetCrafted(
        EquipmentAffixChoice?[] target,
        int slotIndex,
        EquipmentAffixDefinition affix,
        EquipmentAffixCategory expectedCategory,
        string? tierLabel,
        IReadOnlyList<double>? rollValues)
    {
        if (slotIndex < 0 || slotIndex >= CraftedSlotCount || !IsInPool(affix, expectedCategory)
            || IsAffixSelectedElsewhere(affix, expectedCategory, slotIndex)
            || (affix.IsPinnacle && !IsPinnacleAllowedForItemLevel(ItemLevel)))
        {
            return false;
        }

        EquipmentAffixTier? tier = tierLabel is null
            ? affix.DefaultTierForItemLevel(ItemLevel)
            : affix.FindTier(tierLabel);
        if (tier is null || !affix.IsTierAvailable(tier, ItemLevel))
        {
            return false;
        }

        target[slotIndex] = new EquipmentAffixChoice(affix, tier, rollValues);
        return true;
    }

    private bool SetTier(EquipmentAffixChoice?[] target, int slotIndex, EquipmentAffixTier tier)
    {
        if (slotIndex < 0 || slotIndex >= CraftedSlotCount || target[slotIndex] is null || tier is null)
        {
            return false;
        }

        EquipmentAffixChoice current = target[slotIndex]!;
        if (!current.Affix.IsTierAvailable(tier, ItemLevel))
        {
            return false;
        }

        target[slotIndex] = current.WithTier(tier);
        return true;
    }

    private EquipmentAffixChoice? ClampChoiceToItemLevel(EquipmentAffixChoice? choice)
    {
        if (choice is null)
        {
            return null;
        }

        EquipmentAffixTier? tier = choice.Affix.IsTierAvailable(choice.Tier, ItemLevel)
            ? choice.Tier
            : choice.Affix.DefaultTierForItemLevel(ItemLevel);
        return tier is null ? null : choice.WithTier(tier);
    }

    public static void ValidateItemLevel(int itemLevel)
    {
        if (itemLevel < MinItemLevel || itemLevel > MaxItemLevel)
        {
            throw new ArgumentOutOfRangeException(nameof(itemLevel), itemLevel, $"物品等级必须在 {MinItemLevel} ~ {MaxItemLevel} 之间。");
        }
    }

    private IEnumerable<(string Label, EquipmentAffixCategory Category, int Index, EquipmentAffixChoice? Choice)> AllCraftSlots()
    {
        for (int i = 0; i < BaseAffixSlotCount; i++)
        {
            yield return ($"基础词条 {i + 1}", EquipmentAffixCategory.Base, i, _baseAffixes[i]);
        }

        for (int i = 0; i < CraftedSlotCount; i++)
        {
            yield return ($"前缀 {i + 1}", EquipmentAffixCategory.Prefix, i, _prefixes[i]);
        }

        for (int i = 0; i < CraftedSlotCount; i++)
        {
            yield return ($"后缀 {i + 1}", EquipmentAffixCategory.Suffix, i, _suffixes[i]);
        }
    }

    private static string ShortLabel(EquipmentAffixDefinition affix)
    {
        string text = affix.Template.Replace('\n', ' ').Trim();
        return text.Length <= 32 ? text : text[..32] + "…";
    }

    private bool IsInPool(EquipmentAffixDefinition? affix, EquipmentAffixCategory expectedCategory)
        => affix is not null
           && affix.Category == expectedCategory
           && AffixSet is not null
           && AffixSet.ByCategory(expectedCategory).Any(a => string.Equals(a.Id, affix.Id, StringComparison.Ordinal));

    public override string ToString() => $"{Base.Name}（{Definition.Name} · {InstanceId}）";
}

/// <summary>
/// 装备页装配数据：左侧 10 个已装备槽位 + 中间装备库（由右侧「装备新增」加入）。
/// <para>
/// 已装备槽位：武器1 / 武器2 / 头盔 / 胸甲 / 手套 / 鞋子 / 项链 / 戒指1 / 戒指2 / 腰带。
/// 装备库是全部已保存装备的主列表；已装备槽位只是引用装备库中的实例 —— 装备穿戴后仍保留在装备库中，
/// 不会从装备库消失；卸下（选择「无」）只清空槽位引用，从装备库「移除」或清空装备库才会同时卸下对应槽位。
/// 同一个实例最多同时占用一个已装备槽位（换槽穿戴会自动离开原槽位），<b>单手武器例外</b>：同一把单手武器实例可同时装备在武器1与武器2（双持同一把），词缀按两把分别计入。
/// 双手武器规则：武器1装备双手武器时，武器2不能再装备单手 / 双手武器（盾牌不受限）；装上双手武器会自动卸下武器2已装备的武器（仍留在装备库）。
/// </para>
/// </summary>
public sealed class EquipmentLoadout
{
    public const int Weapon1Slot = 0;
    public const int Weapon2Slot = 1;
    public const int HelmetSlot = 2;
    public const int ChestSlot = 3;
    public const int GlovesSlot = 4;
    public const int BootsSlot = 5;
    public const int NecklaceSlot = 6;
    public const int Ring1Slot = 7;
    public const int Ring2Slot = 8;
    public const int BeltSlot = 9;

    /// <summary>已装备槽位数量（10）。</summary>
    public const int SlotCount = 10;

    private static readonly string[] SlotNamesArray =
    {
        "武器1", "武器2", "头盔", "胸甲", "手套", "鞋子", "项链", "戒指1", "戒指2", "腰带",
    };

    private static readonly EquipmentCategory[][] SlotCategoriesArray =
    {
        new[] { EquipmentCategory.OneHand, EquipmentCategory.TwoHand },
        new[] { EquipmentCategory.OneHand, EquipmentCategory.TwoHand, EquipmentCategory.Shield },
        new[] { EquipmentCategory.Head },
        new[] { EquipmentCategory.Chest },
        new[] { EquipmentCategory.Gloves },
        new[] { EquipmentCategory.Boots },
        new[] { EquipmentCategory.Necklace },
        new[] { EquipmentCategory.Ring, EquipmentCategory.SpiritRing },
        new[] { EquipmentCategory.Ring, EquipmentCategory.SpiritRing },
        new[] { EquipmentCategory.Belt },
    };

    private readonly EquipmentDatabase _database;
    private readonly List<EquipmentInstance> _library = new();
    private readonly EquipmentInstance?[] _equipped = new EquipmentInstance[SlotCount];
    private int _nextSequence;

    public EquipmentLoadout(EquipmentDatabase? database = null)
    {
        _database = database ?? EquipmentDatabase.Default;
    }

    /// <summary>10 个槽位的显示名（顺序与槽位索引一致）。</summary>
    public static IReadOnlyList<string> SlotNames { get; } = new ReadOnlyCollection<string>(SlotNamesArray);

    /// <summary>中间装备库中的物品（按加入顺序）。</summary>
    public IReadOnlyList<EquipmentInstance> Library => _library;

    /// <summary>槽位显示名。</summary>
    public static string SlotName(int slot)
    {
        ValidateSlot(slot);
        return SlotNamesArray[slot];
    }

    /// <summary>某槽位可放入的装备分类。</summary>
    public static IReadOnlyList<EquipmentCategory> CategoriesForSlot(int slot)
    {
        ValidateSlot(slot);
        return new ReadOnlyCollection<EquipmentCategory>(SlotCategoriesArray[slot]);
    }

    /// <summary>判断某分类能否放入指定槽位。</summary>
    public static bool IsCategoryAllowed(int slot, EquipmentCategory category)
    {
        ValidateSlot(slot);
        return SlotCategoriesArray[slot].Contains(category);
    }

    /// <summary>获取某槽位已装备的物品；未装备返回 <c>null</c>。</summary>
    public EquipmentInstance? GetEquipped(int slot)
    {
        ValidateSlot(slot);
        return _equipped[slot];
    }

    /// <summary>已穿戴的装备件数（0 ~ 10）。</summary>
    public int EquippedCount => _equipped.Count(e => e is not null);

    /// <summary>
    /// 按装备类型 id 新增一件装备到中间装备库（允许同名多件），返回新实例；<paramref name="itemLevel"/> 默认 100。
    /// 可传 <paramref name="baseId"/> 指定具体装备基底，不传则取该类型下第一个基底。
    /// </summary>
    public EquipmentInstance Add(string equipmentId, int itemLevel = EquipmentInstance.DefaultItemLevel, string? baseId = null)
    {
        EquipmentDefinition definition = _database.Find(equipmentId)
            ?? throw new ArgumentException($"装备物品库中不存在装备：{equipmentId}", nameof(equipmentId));
        EquipmentBaseDefinition resolvedBase = ResolveBaseForType(equipmentId, baseId);
        var instance = new EquipmentInstance($"e{++_nextSequence}", definition, itemLevel: itemLevel, baseDefinition: resolvedBase);
        _library.Add(instance);
        return instance;
    }

    /// <summary>按具体基底 id 直接新增一件装备到装备库（基底必须存在于基底库且类型在装备物品库中）。</summary>
    public EquipmentInstance AddBase(string baseId, int itemLevel = EquipmentInstance.DefaultItemLevel)
    {
        EquipmentBaseDefinition baseDefinition = EquipmentBaseDatabase.Default.Find(baseId)
            ?? throw new ArgumentException($"具体装备基底库中不存在基底：{baseId}", nameof(baseId));
        return Add(baseDefinition.TypeId, itemLevel, baseDefinition.Id);
    }

    /// <summary>
    /// 把传奇装备库中的一件传奇装备加入装备库：名称用传奇装备名、品质暗金色、词缀数量固定（默认全部真实词缀为 T1 普通档，可用
    /// <see cref="EquipmentInstance.SetLegendaryEntryTier"/> 逐条改为 T0 侵蚀档；占位文本原样保留），物品等级取需求等级；
    /// 类型必须在装备物品库中，否则抛 <see cref="ArgumentException"/>。
    /// </summary>
    public EquipmentInstance AddLegendary(
        LegendaryEquipmentDefinition definition,
        string legendaryTier = LegendaryAffixTier.NormalTier)
    {
        ArgumentNullException.ThrowIfNull(definition);
        string normalizedTier = (legendaryTier ?? string.Empty).Trim();
        if (!string.Equals(normalizedTier, LegendaryAffixTier.NormalTier, StringComparison.Ordinal)
            && !string.Equals(normalizedTier, LegendaryAffixTier.CorrodedTier, StringComparison.Ordinal))
        {
            throw new ArgumentException($"传奇装备词缀等级只能是 {LegendaryAffixTier.NormalTier}（T1）或 {LegendaryAffixTier.CorrodedTier}（T0），实际「{legendaryTier}」。", nameof(legendaryTier));
        }

        EquipmentDefinition itemDefinition = _database.Find(definition.TypeId)
            ?? throw new ArgumentException($"装备物品库中不存在传奇装备所属类型：{definition.TypeId}", nameof(definition));
        EquipmentBaseDefinition resolvedBase = ResolveBaseForType(definition.TypeId, null);
        var instance = new EquipmentInstance(
            $"e{++_nextSequence}",
            itemDefinition,
            itemLevel: Math.Clamp(definition.RequiredLevel, EquipmentInstance.MinItemLevel, EquipmentInstance.MaxItemLevel),
            baseDefinition: resolvedBase,
            rarity: EquipmentRarity.Legendary,
            legendary: definition,
            legendaryTier: normalizedTier);
        _library.Add(instance);
        return instance;
    }

    /// <summary>直接新增一件渴瘾装备到装备库（使用其专属词缀库与基底，品质为渴瘾红色，物品等级 1 ~ 100），返回新实例。</summary>
    public EquipmentInstance AddVorax(VoraxLimbDefinition limb, int itemLevel = EquipmentInstance.DefaultItemLevel)
    {
        ArgumentNullException.ThrowIfNull(limb);
        VoraxDatabase db = VoraxDatabase.Default;
        var instance = new EquipmentInstance(
            $"e{++_nextSequence}",
            db.DefinitionOf(limb.Id),
            db.AffixSetOf(limb.Id),
            Math.Clamp(itemLevel, EquipmentInstance.MinItemLevel, EquipmentInstance.MaxItemLevel),
            db.BaseOf(limb.Id),
            EquipmentRarity.Vorax,
            voraxLimb: limb);
        _library.Add(instance);
        return instance;
    }

    /// <summary>创建一件尚未入库的渴瘾装备草稿（使用其专属词缀库，名称红色，默认物品等级 100）。</summary>
    public EquipmentInstance CreateVoraxDraft(VoraxLimbDefinition limb, int itemLevel = EquipmentInstance.DefaultItemLevel)
    {
        ArgumentNullException.ThrowIfNull(limb);
        VoraxDatabase db = VoraxDatabase.Default;
        return new EquipmentInstance(
            "draft",
            db.DefinitionOf(limb.Id),
            db.AffixSetOf(limb.Id),
            itemLevel,
            db.BaseOf(limb.Id),
            EquipmentRarity.Vorax,
            voraxLimb: limb);
    }

    /// <summary>创建一份尚未入库的装备草稿（不写入装备库，供词缀编辑窗口修改并在点「保存装备」时提交）。</summary>
    public EquipmentInstance CreateDraft(EquipmentBaseDefinition baseDefinition, int itemLevel = EquipmentInstance.DefaultItemLevel)
    {
        ArgumentNullException.ThrowIfNull(baseDefinition);
        _ = _database.Find(baseDefinition.TypeId)
            ?? throw new ArgumentException($"基底 {baseDefinition.Name} 的装备类型 {baseDefinition.TypeId} 不在装备物品库中。", nameof(baseDefinition));
        return new EquipmentInstance("draft", _database.Find(baseDefinition.TypeId)!, itemLevel: itemLevel, baseDefinition: baseDefinition);
    }

    /// <summary>按基底 id 创建一份尚未入库的装备草稿。</summary>
    public EquipmentInstance CreateDraft(string baseId, int itemLevel = EquipmentInstance.DefaultItemLevel)
    {
        EquipmentBaseDefinition baseDefinition = EquipmentBaseDatabase.Default.Find(baseId)
            ?? throw new ArgumentException($"具体装备基底库中不存在基底：{baseId}", nameof(baseId));
        return CreateDraft(baseDefinition, itemLevel);
    }

    /// <summary>提交一份新建草稿到装备库：只有满足保存规则（至臻 ≤ 2、进阶 ≤ 2、无重复词缀）才入库并分配正式实例 id。</summary>
    public bool TryCommitNewDraft(EquipmentInstance draft, out EquipmentInstance? saved)
    {
        saved = null;
        if (draft is null || !draft.CanSave
            || (!draft.IsVorax && _database.Find(draft.Base.TypeId) is null))
        {
            return false;
        }

        EquipmentInstance instance = draft.CreateCopy($"e{++_nextSequence}");
        _library.Add(instance);
        saved = instance;
        return true;
    }

    /// <summary>把草稿的词缀与物品等级保存到装备库或已穿戴槽位中的目标实例；超限或基底不一致返回 <c>false</c> 且不修改目标。</summary>
    public bool TrySaveDraftTo(string instanceId, EquipmentInstance draft)
    {
        if (string.IsNullOrEmpty(instanceId) || draft is null || !draft.CanSave)
        {
            return false;
        }

        EquipmentInstance? target = _library.FirstOrDefault(i => string.Equals(i.InstanceId, instanceId, StringComparison.Ordinal))
            ?? _equipped.FirstOrDefault(i => i is not null && string.Equals(i.InstanceId, instanceId, StringComparison.Ordinal));
        if (target is null || !string.Equals(target.Base.Id, draft.Base.Id, StringComparison.Ordinal))
        {
            return false;
        }

        target.CopyCraftFrom(draft);
        return true;
    }

    private static EquipmentBaseDefinition ResolveBaseForType(string typeId, string? baseId)
    {
        EquipmentBaseDefinition? resolved = baseId is null
            ? EquipmentBaseDatabase.Default.ByTypeId(typeId).FirstOrDefault()
            : EquipmentBaseDatabase.Default.Find(baseId);
        if (resolved is null)
        {
            throw new ArgumentException($"找不到具体装备基底：{baseId ?? "(默认)"}", nameof(baseId));
        }

        if (!string.Equals(resolved.TypeId, typeId, StringComparison.Ordinal))
        {
            throw new ArgumentException($"基底 {resolved.Name} 属于类型 {resolved.TypeId}，不属于 {typeId}。", nameof(baseId));
        }

        return resolved;
    }

    /// <summary>从装备库移除一件物品，并同步卸下引用了该实例的已装备槽位；不存在返回 <c>false</c>。</summary>
    public bool Remove(string instanceId)
    {
        int index = FindLibraryIndex(instanceId);
        if (index < 0)
        {
            return false;
        }

        _library.RemoveAt(index);
        for (int slot = 0; slot < SlotCount; slot++)
        {
            if (_equipped[slot] is { } equipped
                && string.Equals(equipped.InstanceId, instanceId, StringComparison.Ordinal))
            {
                _equipped[slot] = null;
            }
        }

        return true;
    }

    /// <summary>清空装备库，并同步卸下全部已装备槽位（槽位引用均来自装备库）。</summary>
    public void ClearLibrary()
    {
        _library.Clear();
        Array.Clear(_equipped, 0, _equipped.Length);
    }

    /// <summary>武器分类（单手 / 双手）判定；盾牌不算武器。</summary>
    public static bool IsWeaponCategory(EquipmentCategory category)
        => category is EquipmentCategory.OneHand or EquipmentCategory.TwoHand;

    /// <summary>武器1是否装备了双手武器（此时武器2不能再装备任何武器）。</summary>
    public bool HasTwoHandInWeapon1 => _equipped[Weapon1Slot]?.Definition.Category == EquipmentCategory.TwoHand;

    /// <summary>双手武器占用规则说明：武器1持双手武器时武器2不可再放单手或双手武器（仍可选「无」或盾牌）。</summary>
    public const string TwoHandWeapon2RestrictionText = "武器1已装备双手武器，武器2不能再带武器（可卸下或换为单手武器后恢复）";

    /// <summary>判断某分类当前是否因「武器1双手武器」规则被禁止放入指定槽位。</summary>
    public bool IsBlockedByTwoHandRule(int slot, EquipmentCategory category)
    {
        ValidateSlot(slot);
        return slot == Weapon2Slot && IsWeaponCategory(category) && HasTwoHandInWeapon1;
    }

    /// <summary>已装备的渴瘾装备件数（按不同实例计，0 或 1）。</summary>
    public int EquippedVoraxCount => _equipped.OfType<EquipmentInstance>().Where(e => e.IsVorax).Select(e => e.InstanceId).Distinct().Count();

    /// <summary>是否已装备一件渴瘾装备（此时不能再装备第二件渴瘾装备）。</summary>
    public bool HasEquippedVorax => EquippedVoraxCount >= VoraxDatabase.Default.MaxEquipped;

    /// <summary>渴瘾装备唯一穿戴规则说明：最多同时穿戴 1 件渴瘾装备。</summary>
    public const string VoraxRestrictionText = "最多同时穿戴 1 件渴瘾装备，请先卸下已装备的渴瘾装备";

    /// <summary>判断指定渴瘾装备实例当前是否因「只能带一件渴瘾装备」规则被禁止放入指定槽位（同槽位替换不受限）。</summary>
    public bool IsBlockedByVoraxRule(EquipmentInstance item, int slot)
    {
        ValidateSlot(slot);
        return item.IsVorax && _equipped.Select((e, i) => (e, i)).Any(x => x.i != slot && x.e is not null && !ReferenceEquals(x.e, item) && x.e.IsVorax);
    }

    /// <summary>装备库中可放入指定槽位的候选物品（排除被双手武器规则限制的武器2武器候选与第二件渴瘾装备）。</summary>
    public IReadOnlyList<EquipmentInstance> CandidatesForSlot(int slot)
    {
        ValidateSlot(slot);
        return _library.Where(i => IsCategoryAllowed(slot, i.Definition.Category)
            && !IsBlockedByTwoHandRule(slot, i.Definition.Category)
            && !IsBlockedByVoraxRule(i, slot)).ToList();
    }

    /// <summary>判断指定装备库实例当前能否装备到指定槽位（部位分类匹配 + 不违反双手武器与渴瘾唯一规则）。</summary>
    public bool CanEquip(string instanceId, int slot)
    {
        ValidateSlot(slot);
        int index = FindLibraryIndex(instanceId);
        if (index < 0)
        {
            return false;
        }

        EquipmentCategory category = _library[index].Definition.Category;
        return IsCategoryAllowed(slot, category)
            && !IsBlockedByTwoHandRule(slot, category)
            && !IsBlockedByVoraxRule(_library[index], slot);
    }

    /// <summary>是否允许同一实例同时装备在指定两个槽位：仅单手武器允许同时占武器1与武器2（双持同一把），其余装备与双手武器均不允许。</summary>
    public static bool CanShareInstanceBetweenSlots(EquipmentInstance item, int otherSlot, int slot)
        => item.Definition.Category == EquipmentCategory.OneHand
            && ((otherSlot == Weapon1Slot && slot == Weapon2Slot) || (otherSlot == Weapon2Slot && slot == Weapon1Slot));

    /// <summary>
    /// 把装备库中的指定实例装备到某槽位：实例仍保留在装备库中；若它已装备在其他槽位，通常先从原槽位移除再装入新槽位
    /// （例外：单手武器装入武器1 / 武器2时，若已装在另一武器槽则保留，形成同一把单手武器双持）。
    /// 实例不在装备库、分类与该槽位不匹配，或违反「武器1持双手武器时武器2不能带武器」「最多同时穿戴 1 件渴瘾装备」规则时返回 <c>false</c>（不改变任何状态）。
    /// 当把双手武器装入武器1时，若武器2原本装备了武器（单手 / 双手），会自动卸下武器2的武器（仍保留在装备库）。
    /// </summary>
    public bool Equip(string instanceId, int slot)
    {
        ValidateSlot(slot);
        int index = FindLibraryIndex(instanceId);
        if (index < 0)
        {
            return false;
        }

        EquipmentInstance item = _library[index];
        if (!IsCategoryAllowed(slot, item.Definition.Category)
            || IsBlockedByTwoHandRule(slot, item.Definition.Category)
            || IsBlockedByVoraxRule(item, slot))
        {
            return false;
        }

        for (int other = 0; other < SlotCount; other++)
        {
            if (other != slot && ReferenceEquals(_equipped[other], item) && !CanShareInstanceBetweenSlots(item, other, slot))
            {
                _equipped[other] = null;
            }
        }

        _equipped[slot] = item;

        if (slot == Weapon1Slot
            && item.Definition.Category == EquipmentCategory.TwoHand
            && _equipped[Weapon2Slot] is { } offHand
            && IsWeaponCategory(offHand.Definition.Category))
        {
            _equipped[Weapon2Slot] = null;
        }

        return true;
    }

    /// <summary>
    /// 自动装备：单手武器只装在一个武器槽且另一武器槽为空且可兼容时，补入另一武器槽实现同一把双持；
    /// 其余已穿戴情形保持不变。未穿戴时优先放入第一个可兼容的空槽位，若兼容槽位都已满则替换第一个兼容槽位（跳过被双手武器 / 渴瘾唯一规则限制的槽位）。
    /// </summary>
    public bool EquipAuto(string instanceId)
    {
        int libraryIndex = FindLibraryIndex(instanceId);
        if (libraryIndex < 0)
        {
            return false;
        }

        EquipmentInstance item = _library[libraryIndex];
        int equippedSlot = -1;
        for (int slot = 0; slot < SlotCount; slot++)
        {
            if (_equipped[slot] is { } equipped
                && string.Equals(equipped.InstanceId, instanceId, StringComparison.Ordinal))
            {
                equippedSlot = slot;
                break;
            }
        }

        if (equippedSlot >= 0)
        {
            if (item.Definition.Category == EquipmentCategory.OneHand)
            {
                int otherWeaponSlot = equippedSlot == Weapon1Slot ? Weapon2Slot
                    : equippedSlot == Weapon2Slot ? Weapon1Slot
                    : -1;
                if (otherWeaponSlot >= 0 && _equipped[otherWeaponSlot] is null && CanEquip(instanceId, otherWeaponSlot))
                {
                    return Equip(instanceId, otherWeaponSlot);
                }
            }

            return true;
        }
        EquipmentCategory category = item.Definition.Category;
        int firstCompatible = -1;
        for (int slot = 0; slot < SlotCount; slot++)
        {
            if (!IsCategoryAllowed(slot, category)
                || IsBlockedByTwoHandRule(slot, category)
                || IsBlockedByVoraxRule(item, slot))
            {
                continue;
            }

            if (_equipped[slot] is null)
            {
                return Equip(instanceId, slot);
            }

            if (firstCompatible < 0)
            {
                firstCompatible = slot;
            }
        }

        return firstCompatible >= 0 && Equip(instanceId, firstCompatible);
    }

    /// <summary>卸下某槽位的装备（装备本来就保留在装备库中，卸下不会产生重复项）；槽位为空返回 <c>null</c>。</summary>
    public EquipmentInstance? Unequip(int slot)
    {
        ValidateSlot(slot);
        EquipmentInstance? item = _equipped[slot];
        if (item is null)
        {
            return null;
        }

        _equipped[slot] = null;
        return item;
    }

    private int FindLibraryIndex(string? instanceId)
        => string.IsNullOrEmpty(instanceId)
            ? -1
            : _library.FindIndex(i => string.Equals(i.InstanceId, instanceId, StringComparison.Ordinal));

    private static void ValidateSlot(int slot)
    {
        if (slot < 0 || slot >= SlotCount)
        {
            throw new ArgumentOutOfRangeException(nameof(slot), slot, $"装备槽位索引必须在 0 ~ {SlotCount - 1} 之间。");
        }
    }
}
