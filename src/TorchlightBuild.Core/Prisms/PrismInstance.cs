using System.Collections.ObjectModel;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core.Prisms;

/// <summary>
/// 一枚异度棱镜 / 逆像实例：物品定义 + 3 个随机词缀孔位 + 可选的安装位置。
/// <para>
/// 安装位置由天赋板槽位（1 ~ 4）、天赋节点 id 与节点坐标（列 0 ~ 6 / 行 0 ~ 4）确定。
/// 未安装的实例仍可进行校准，但不会影响天赋板加点规则。
/// </para>
/// </summary>
public sealed class PrismInstance
{
    private readonly PrismAffixDefinition?[] _affixes;

    public PrismInstance(string instanceId, PrismDefinition definition, int affixSlotCount = 3)
    {
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            throw new ArgumentException("棱镜实例 id 不能为空。", nameof(instanceId));
        }

        Definition = definition ?? throw new ArgumentNullException(nameof(definition));
        if (affixSlotCount != 3)
        {
            throw new ArgumentOutOfRangeException(nameof(affixSlotCount), affixSlotCount, "异度棱镜固定为 3 个随机词缀孔位。");
        }

        InstanceId = instanceId;
        _affixes = new PrismAffixDefinition?[affixSlotCount];
        AffixSlots = new ReadOnlyCollection<PrismAffixDefinition?>(_affixes);
    }

    public string InstanceId { get; }

    internal int? ImportedItemLevel { get; set; }
    internal int? ImportedPlasticity { get; set; }
    internal System.Text.Json.JsonElement? ImportedMirrorEffectPct { get; set; }

    public PrismDefinition Definition { get; }

    public bool IsInverse => Definition.IsInverse;

    public string DisplayName => Definition.Name;

    /// <summary>3 个词缀孔位（影响范围 / 附加效果 / 传奇机制）；空位为 <c>null</c>。</summary>
    public IReadOnlyList<PrismAffixDefinition?> AffixSlots { get; }

    /// <summary>已校准的词缀数量。</summary>
    public int AffixCount => _affixes.Count(a => a is not null);

    /// <summary>是否尚未校准任何词缀。</summary>
    public bool HasNoAffixes => AffixCount == 0;

    /// <summary>天赋板槽位（1 ~ 4）；未安装为 <c>null</c>。</summary>
    public int? BoardSlotNumber { get; private set; }

    /// <summary>安装位置的天赋节点 id；未安装为 <c>null</c>。</summary>
    public string? NodeId { get; private set; }

    /// <summary>棱镜所在格列号（0 ~ 6）。</summary>
    public int PrismColumn { get; private set; }

    /// <summary>棱镜所在格行号（0 ~ 4）。</summary>
    public int PrismRow { get; private set; }

    /// <summary>是否已安装到天赋板。</summary>
    public bool IsInstalled => BoardSlotNumber is not null;

    /// <summary>当前生效的范围形状：范围词缀指定的形状，否则为默认 1 × 1。</summary>
    public PrismRangeShape RangeShape => GetAffix(PrismAffixSlot.Range)?.Shape ?? PrismRangeShape.Default;

    public PrismAffixDefinition? RangeAffix => GetAffix(PrismAffixSlot.Range);

    public PrismAffixDefinition? RareAffix => GetAffix(PrismAffixSlot.Rare);

    public PrismAffixDefinition? LegendaryAffix => GetAffix(PrismAffixSlot.Legendary);

    /// <summary>取指定孔位词缀；无效孔位返回 <c>null</c>。</summary>
    public PrismAffixDefinition? GetAffix(PrismAffixSlot slot)
        => slot is >= PrismAffixSlot.Range and <= PrismAffixSlot.Legendary ? _affixes[(int)slot] : null;

    /// <summary>
    /// 设置指定孔位词缀；孔位与词缀类别不匹配时返回 <c>false</c>；<paramref name="affix"/> 为 <c>null</c> 表示清空。
    /// </summary>
    public bool SetAffix(PrismAffixSlot slot, PrismAffixDefinition? affix)
    {
        if (slot is < PrismAffixSlot.Range or > PrismAffixSlot.Legendary)
        {
            return false;
        }

        if (affix is not null && !affix.IsCompatibleWith(slot))
        {
            return false;
        }

        int index = (int)slot;
        if (ReferenceEquals(_affixes[index], affix))
        {
            return false;
        }

        _affixes[index] = affix;
        return true;
    }

    /// <summary>清空指定孔位词缀。</summary>
    public bool ClearAffix(PrismAffixSlot slot) => SetAffix(slot, null);

    /// <summary>清空全部随机词缀（还原为未校准状态）。</summary>
    public bool ClearAffixes()
    {
        bool changed = false;
        for (int i = 0; i < _affixes.Length; i++)
        {
            if (_affixes[i] is not null)
            {
                _affixes[i] = null;
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>
    /// 安装到指定天赋板槽位 / 节点；参数非法返回 <c>false</c>。
    /// 允许重复安装（移动位置时直接覆盖旧位置）。
    /// </summary>
    public bool Install(int boardSlotNumber, string nodeId, int column, int row)
    {
        if (boardSlotNumber < 1 || boardSlotNumber > TalentRules.SlotCount)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(nodeId))
        {
            return false;
        }

        if (column < 0 || column >= TalentTreeRules.ColumnCount || row < 0 || row >= TalentTreeRules.RowCount)
        {
            return false;
        }

        if (BoardSlotNumber == boardSlotNumber
            && string.Equals(NodeId, nodeId, StringComparison.Ordinal)
            && PrismColumn == column
            && PrismRow == row)
        {
            return false;
        }

        BoardSlotNumber = boardSlotNumber;
        NodeId = nodeId;
        PrismColumn = column;
        PrismRow = row;
        return true;
    }

    /// <summary>卸下棱镜（保留校准结果）；未安装返回 <c>false</c>。</summary>
    public bool Uninstall()
    {
        if (!IsInstalled)
        {
            return false;
        }

        BoardSlotNumber = null;
        NodeId = null;
        PrismColumn = 0;
        PrismRow = 0;
        return true;
    }

    /// <summary>指定天赋节点是否被当前棱镜覆盖（即棱镜安装在该节点上）。</summary>
    public bool IsHostNode(string? nodeId)
        => IsInstalled && !string.IsNullOrWhiteSpace(nodeId)
            && string.Equals(NodeId, nodeId, StringComparison.Ordinal);

    /// <summary>指定天赋板格是否在当前棱镜影响范围内。</summary>
    public bool Covers(int column, int row)
        => IsInstalled && RangeShape.Contains(PrismColumn, PrismRow, column, row);

    /// <summary>指定天赋节点是否在当前棱镜影响范围内。</summary>
    public bool Covers(TalentTreeNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return Covers(node.Column, node.Row);
    }

    /// <summary>复制一份独立实例（词缀与安装位置一致，后续修改互不影响）。</summary>
    public PrismInstance CreateCopy(string? instanceId = null)
    {
        var copy = new PrismInstance(instanceId ?? InstanceId, Definition, _affixes.Length);
        for (int i = 0; i < _affixes.Length; i++)
        {
            copy._affixes[i] = _affixes[i];
        }

        if (IsInstalled)
        {
            copy.Install(BoardSlotNumber!.Value, NodeId!, PrismColumn, PrismRow);
        }

        return copy;
    }

    public override string ToString() => IsInstalled
        ? $"{DisplayName}（{BoardSlotNumber} 号板 · {PrismColumn + 1} 列 {PrismRow + 1} 行）"
        : $"{DisplayName}（未安装）";
}
