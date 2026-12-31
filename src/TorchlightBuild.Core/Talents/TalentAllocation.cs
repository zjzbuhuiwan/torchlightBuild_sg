using TorchlightBuild.Core.Prisms;

namespace TorchlightBuild.Core.Talents;

/// <summary>给天赋节点加点时的判定结果。</summary>
public enum TalentAllocateBlock
{
    /// <summary>可以加点。</summary>
    None,

    /// <summary>该节点已加满。</summary>
    Maxed,

    /// <summary>角色可用天赋点不足（已用达到 等级 − 1 + 16）。</summary>
    NoPoints,

    /// <summary>本板已投入的天赋点未达到该节点所在列的门槛（0 / 3 / 6 / 9 / 12 / 15 / 18）。</summary>
    BoardPoints,

    /// <summary>前置节点未满足要求（中型天赋要求前置小型天赋加满；其余要求前置至少投入 1 点）。</summary>
    Prerequisite,
}

/// <summary>
/// 单块天赋板的加点状态：每个节点已投入的点数 + 每个核心天赋门槛组当前选中的核心天赋。
/// <para>
/// 规则（与 <c>AGENTS.md</c> 7.7 一致）：
/// 1) 每点消耗 1 点角色可用天赋点（4 块板共享总池：等级 − 1 + 16）；
/// 2) 节点可加点的前提：未加满、总池还有剩余、本板已投入点数 ≥ 节点 <see cref="TalentTreeNode.RequiredPoints"/>、
///    且前置满足要求（<b>中型天赋必须前置小型天赋加满（3/3）才可点</b>；传奇中型天赋要求前置至少投入 1 点）；
/// 3) 核心天赋不消耗天赋点：本板已投入点数达到门槛（12 / 24）后可任选 1 个，可随时切换；
///    本板点数因减点跌破门槛时自动清空该组选择；
/// 4) 减点保持状态合法：不能把节点减到 0 而仍有依赖它的后续节点投入了点数，也不能让本板点数跌破其他已加点节点的列门槛。
/// </para>
/// </summary>
public sealed class TalentBoardAllocation
{
    private readonly TalentTree _tree;
    private readonly Dictionary<string, int> _nodeIndex;
    private readonly Dictionary<string, int> _coreIndex;
    private readonly int[] _points;
    private readonly int[] _coreSelection;      // 每个门槛组选中的核心天赋在 _groupCoreIndexes 中的下标（-1 = 未选）
    private readonly List<int>[] _groupCoreIndexes;
    private readonly int[] _coreGroupOfNode;    // 核心天赋下标 → 门槛组下标
    private readonly List<int> _order = new();   // 加点顺序（记录每次加点的节点下标；减点时移除最后一次）

    public TalentBoardAllocation(TalentBoard board)
    {
        ArgumentNullException.ThrowIfNull(board);

        Board = board;
        _tree = board.Tree;
        _nodeIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < _tree.Nodes.Count; i++)
        {
            _nodeIndex[_tree.Nodes[i].Id] = i;
        }

        _points = new int[_tree.Nodes.Count];

        _coreIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        var groupCore = new List<List<int>>();
        var groupOfNode = new int[_tree.CoreNodes.Count];
        for (int group = 0; group < _tree.CoreThresholds.Count; group++)
        {
            int threshold = _tree.CoreThresholds[group];
            var indexes = new List<int>();
            for (int i = 0; i < _tree.CoreNodes.Count; i++)
            {
                if (_tree.CoreNodes[i].RequiredPoints != threshold)
                {
                    continue;
                }

                _coreIndex[_tree.CoreNodes[i].Id] = i;
                groupOfNode[i] = group;
                indexes.Add(i);
            }

            groupCore.Add(indexes);
        }

        _groupCoreIndexes = groupCore.ToArray();
        _coreGroupOfNode = groupOfNode;
        _coreSelection = Enumerable.Repeat(-1, _tree.CoreThresholds.Count).ToArray();
    }

    /// <summary>所属天赋板。</summary>
    public TalentBoard Board { get; }

    /// <summary>所属天赋板的天赋树。</summary>
    public TalentTree Tree => _tree;

    /// <summary>本板已投入的天赋点总数。</summary>
    public int Spent { get; private set; }

    /// <summary>某节点已投入的点数（0 = 未激活）。</summary>
    public int PointsOf(string nodeId)
    {
        if (nodeId is null || !_nodeIndex.TryGetValue(nodeId, out int index))
        {
            throw new ArgumentException($"天赋节点不存在：{nodeId}", nameof(nodeId));
        }

        return _points[index];
    }

    /// <summary>前置节点需要投入的点数：中型天赋要求前置小型天赋加满（MaxPoints），其余有前置节点要求至少 1 点，无前置为 0。</summary>
    public static int RequiredPrerequisitePoints(TalentTreeNode node, TalentTreeNode? prerequisiteNode)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.PrerequisiteId is null || prerequisiteNode is null)
        {
            return 0;
        }

        return node.Kind == TalentNodeKind.Medium ? prerequisiteNode.MaxPoints : 1;
    }

    /// <summary>
    /// 某节点的前置条件是否已满足（中型天赋需前置小型天赋加满，无前置视为已满足）。
    /// 若异度棱镜传奇词缀提供「无视前置点数要求」，则范围内对应类型的节点直接视为满足。
    /// </summary>
    public bool IsPrerequisiteActive(TalentTreeNode node, PrismBoardContext? prism = null)
    {
        ArgumentNullException.ThrowIfNull(node);
        if (node.IsMirrorOnly) return prism?.IsMirrorTarget(node) == true;
        if (node.PrerequisiteId is null)
        {
            return true;
        }

        if (prism is not null && prism.IgnoresPrerequisite(node))
        {
            return true;
        }

        TalentTreeNode prerequisite = _tree.Nodes[_nodeIndex[node.PrerequisiteId]];
        return _points[_nodeIndex[prerequisite.Id]] >= RequiredPrerequisitePoints(node, prerequisite);
    }

    /// <summary>
    /// 节点在异度棱镜加成下的实际上限：基础 <see cref="TalentTreeNode.MaxPoints"/> + 范围内传奇词缀的「额外加点 N 次」。
    /// </summary>
    public int EffectiveMaxPoints(TalentTreeNode node, PrismBoardContext? prism = null)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.MaxPoints + (prism?.BonusMaxPoints(node) ?? 0);
    }

    /// <summary>指定门槛组当前选中的核心天赋；未选返回 <c>null</c>。</summary>
    public TalentCoreNode? SelectedCoreFor(int requiredPoints)
    {
        int group = GroupOfThreshold(requiredPoints);
        int selected = _coreSelection[group];
        return selected < 0 ? null : _tree.CoreNodes[selected];
    }

    /// <summary>指定核心天赋是否被选中。</summary>
    public bool IsCoreSelected(string coreId)
    {
        int index = CoreIndex(coreId);
        return _coreSelection[_coreGroupOfNode[index]] == index;
    }

    /// <summary>
    /// 判断能否给指定节点加 1 点（<paramref name="remainingPoints"/> = 角色剩余可用天赋点）。
    /// <paramref name="prism"/> 不为空时应用异度棱镜的额外加点上限与无视前置规则。
    /// </summary>
    public TalentAllocateBlock CanAllocate(string nodeId, int remainingPoints, PrismBoardContext? prism = null)
    {
        TalentTreeNode node = Node(nodeId);
        int index = _nodeIndex[node.Id];
        if (_points[index] >= EffectiveMaxPoints(node, prism))
        {
            return TalentAllocateBlock.Maxed;
        }

        if (remainingPoints <= 0)
        {
            return TalentAllocateBlock.NoPoints;
        }

        if (Spent < node.RequiredPoints)
        {
            return TalentAllocateBlock.BoardPoints;
        }

        if (!IsPrerequisiteActive(node, prism))
        {
            return TalentAllocateBlock.Prerequisite;
        }

        return TalentAllocateBlock.None;
    }

    /// <summary>给指定节点加 1 点；失败（见 <see cref="CanAllocate"/>）返回 <c>false</c>。</summary>
    public bool TryAllocate(string nodeId, int remainingPoints, PrismBoardContext? prism = null)
    {
        if (CanAllocate(nodeId, remainingPoints, prism) != TalentAllocateBlock.None)
        {
            return false;
        }

        int index = _nodeIndex[nodeId];
        _points[index]++;
        Spent++;
        _order.Add(index);
        return true;
    }

    /// <summary>
    /// 校验当前加点在给定棱镜规则下是否仍然合法（安装 / 移除 / 更换棱镜后调用）。
    /// 例如移除「额外加点」后节点点数超过基础上限、移除「无视前置」后传奇中型天赋前置不再满足，
    /// 这些情况返回 <c>false</c>，由调用方重置天赋板。
    /// </summary>
    public bool ValidateWithPrism(PrismBoardContext? prism = null)
    {
        for (int i = 0; i < _tree.Nodes.Count; i++)
        {
            TalentTreeNode node = _tree.Nodes[i];
            if (_points[i] <= 0)
            {
                continue;
            }

            if (_points[i] > EffectiveMaxPoints(node, prism))
            {
                return false;
            }

            if (!IsPrerequisiteActive(node, prism))
            {
                return false;
            }
        }

        for (int group = 0; group < _tree.CoreThresholds.Count; group++)
        {
            if (_coreSelection[group] >= 0 && _coreSelection[group] < _tree.CoreNodes.Count)
            {
                TalentCoreNode core = _tree.CoreNodes[_coreSelection[group]];
                if (Spent < core.RequiredPoints)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// 判断能否给指定节点减 1 点；不能时通过 <paramref name="reason"/> 返回原因。
    /// <paramref name="prism"/> 不为空时，范围内「无视前置点数要求」的后续节点不再阻止前置减点。
    /// </summary>
    public bool CanDeallocate(string nodeId, out string? reason, PrismBoardContext? prism = null)
    {
        TalentTreeNode node = Node(nodeId);
        int index = _nodeIndex[node.Id];
        if (_points[index] <= 0)
        {
            reason = "尚未投入天赋点。";
            return false;
        }

        int after = _points[index] - 1;
        int newSpent = Spent - 1;

        foreach (string dependentId in _tree.DependentsOf(node.Id))
        {
            int dependentIndex = _nodeIndex[dependentId];
            if (_points[dependentIndex] <= 0)
            {
                continue;
            }

            TalentTreeNode dependent = _tree.Nodes[dependentIndex];
            if (prism is not null && prism.IgnoresPrerequisite(dependent))
            {
                continue;
            }

            int needed = RequiredPrerequisitePoints(dependent, node);
            if (after < needed)
            {
                reason = after == 0
                    ? "需先取消依赖该节点的后续天赋。"
                    : $"前置天赋需保持 {needed} 点才能支撑后续天赋，需先取消依赖该节点的后续天赋。";
                return false;
            }
        }

        // 节点减点后仍有剩余点数时，本板点数不能跌破它自己的列门槛；
        // 减到 0 时该节点已不占点数，只需保证其他仍投入点数的节点门槛不被跌破（见下方循环）
        if (after > 0 && newSpent < node.RequiredPoints)
        {
            reason = $"减少后本板天赋点不足 {node.RequiredPoints} 点（该节点所在列门槛）。";
            return false;
        }

        foreach (TalentTreeNode other in _tree.Nodes)
        {
            if (other.Id == node.Id)
            {
                continue;
            }

            if (_points[_nodeIndex[other.Id]] > 0 && other.RequiredPoints > newSpent)
            {
                reason = $"减少后本板天赋点将低于其他已加点节点的门槛（{other.RequiredPoints} 点）。";
                return false;
            }
        }

        reason = null;
        return true;
    }

    /// <summary>给指定节点减 1 点（返还 1 点天赋点）；不合法（见 <see cref="CanDeallocate"/>）返回 <c>false</c>。</summary>
    public bool TryDeallocate(string nodeId, PrismBoardContext? prism = null)
    {
        if (!CanDeallocate(nodeId, out _, prism))
        {
            return false;
        }

        int index = _nodeIndex[nodeId];
        _points[index]--;
        Spent--;
        for (int i = _order.Count - 1; i >= 0; i--)
        {
            if (_order[i] == index)
            {
                _order.RemoveAt(i);
                break;
            }
        }

        ClearCoreSelectionsAboveSpent();
        return true;
    }

    /// <summary>选择某个核心天赋（同门槛组内互斥：直接替换该组已选项；不消耗天赋点）。</summary>
    public bool TrySelectCore(string coreId)
    {
        int index = CoreIndex(coreId);
        TalentCoreNode core = _tree.CoreNodes[index];
        if (Spent < core.RequiredPoints)
        {
            return false;
        }

        _coreSelection[_coreGroupOfNode[index]] = index;
        return true;
    }

    /// <summary>取消选择某个已选中的核心天赋。</summary>
    public bool TryDeselectCore(string coreId)
    {
        int index = CoreIndex(coreId);
        int group = _coreGroupOfNode[index];
        if (_coreSelection[group] != index)
        {
            return false;
        }

        _coreSelection[group] = -1;
        return true;
    }

    /// <summary>清空本板全部加点与核心天赋选择（保留天赋板本身）。</summary>
    public void Reset()
    {
        Array.Clear(_points);
        Array.Fill(_coreSelection, -1);
        _order.Clear();
        Spent = 0;
    }

    /// <summary>
    /// 撤回最近一次加点（按加点顺序 LIFO；用于角色等级下降导致总点数不足时裁剪）。
    /// 最近加的点必然满足前置 / 门槛约束，撤回后状态仍然合法。
    /// </summary>
    internal bool TryRemoveLastPoint()
    {
        if (_order.Count == 0)
        {
            return false;
        }

        int index = _order[^1];
        _order.RemoveAt(_order.Count - 1);
        _points[index]--;
        Spent--;
        ClearCoreSelectionsAboveSpent();
        return true;
    }

    private void ClearCoreSelectionsAboveSpent()
    {
        for (int group = 0; group < _tree.CoreThresholds.Count; group++)
        {
            if (_tree.CoreThresholds[group] > Spent)
            {
                _coreSelection[group] = -1;
            }
        }
    }

    private int GroupOfThreshold(int requiredPoints)
    {
        for (int i = 0; i < _tree.CoreThresholds.Count; i++)
        {
            if (_tree.CoreThresholds[i] == requiredPoints)
            {
                return i;
            }
        }

        throw new ArgumentException($"该天赋板没有 {requiredPoints} 点的核心天赋组。", nameof(requiredPoints));
    }

    private TalentTreeNode Node(string nodeId)
    {
        if (nodeId is null || !_nodeIndex.TryGetValue(nodeId, out int index))
        {
            throw new ArgumentException($"天赋节点不存在：{nodeId}", nameof(nodeId));
        }

        return _tree.Nodes[index];
    }

    private int CoreIndex(string coreId)
    {
        if (coreId is null || !_coreIndex.TryGetValue(coreId, out int index))
        {
            throw new ArgumentException($"核心天赋不存在：{coreId}", nameof(coreId));
        }

        return index;
    }
}

/// <summary>
/// 玩家 4 个天赋板槽位（1 ~ 4 号）的加点总状态：共享角色可用天赋点（等级 − 1 + 16）。
/// <para>
/// 槽位编号与 <see cref="TalentRules"/> 一致（1 ~ 4）；每块板装入时新建一份 <see cref="TalentBoardAllocation"/>，
/// 重选 / 清空该槽位会丢弃它的加点。加点按全局顺序记录，角色等级下降时按 LIFO 撤回超出总点数的加点，保证状态始终合法。
/// </para>
/// </summary>
public sealed class TalentLoadout
{
    private readonly TalentBoardAllocation?[] _slots = new TalentBoardAllocation?[TalentRules.SlotCount];
    private readonly List<(int SlotNumber, string NodeId)> _history = new();

    /// <summary>指定槽位（1 ~ 4）的加点状态；空槽位为 <c>null</c>。</summary>
    public TalentBoardAllocation? GetSlot(int slotNumber)
    {
        ValidateSlot(slotNumber);
        return _slots[slotNumber - 1];
    }

    /// <summary>为指定槽位装入天赋板（会丢弃该槽位原有的加点与核心天赋选择）。</summary>
    public TalentBoardAllocation SetBoard(int slotNumber, TalentBoard board)
    {
        ValidateSlot(slotNumber);
        ArgumentNullException.ThrowIfNull(board);

        ClearHistoryOfSlot(slotNumber);
        var allocation = new TalentBoardAllocation(board);
        _slots[slotNumber - 1] = allocation;
        return allocation;
    }

    /// <summary>清空指定槽位已选的天赋板及其加点。</summary>
    public void ClearBoard(int slotNumber)
    {
        ValidateSlot(slotNumber);
        ClearHistoryOfSlot(slotNumber);
        _slots[slotNumber - 1] = null;
    }

    /// <summary>重置指定槽位的加点（保留天赋板选择）。</summary>
    public void ResetSlot(int slotNumber)
    {
        TalentBoardAllocation? allocation = GetSlot(slotNumber);
        if (allocation is null)
        {
            return;
        }

        ClearHistoryOfSlot(slotNumber);
        allocation.Reset();
    }

    /// <summary>4 块天赋板合计已投入的天赋点。</summary>
    public int TotalSpent => _slots.Sum(s => s?.Spent ?? 0);

    /// <summary>剩余可用天赋点 = 总天赋点（等级 − 1 + 16）− 已用（不会小于 0）。</summary>
    public int Remaining(int totalPoints) => Math.Max(0, totalPoints - TotalSpent);

    /// <summary>
    /// 给指定槽位的节点加 1 点（总池 = <paramref name="totalPoints"/>）；失败返回 <c>false</c>。
    /// <paramref name="prism"/> 不为空时应用异度棱镜的额外加点 / 无视前置规则。
    /// </summary>
    public bool TryAllocate(int slotNumber, string nodeId, int totalPoints, PrismBoardContext? prism = null)
    {
        TalentBoardAllocation? allocation = GetSlot(slotNumber);
        if (allocation is null)
        {
            return false;
        }

        if (!allocation.TryAllocate(nodeId, Remaining(totalPoints), prism))
        {
            return false;
        }

        _history.Add((slotNumber, nodeId));
        return true;
    }

    /// <summary>指定槽位的加点在给定棱镜规则下是否仍然合法（未装天赋板视为合法）。</summary>
    public bool IsValidWithPrism(int slotNumber, PrismBoardContext? prism = null)
    {
        ValidateSlot(slotNumber);
        return GetSlot(slotNumber)?.ValidateWithPrism(prism) ?? true;
    }

    /// <summary>给指定槽位的节点减 1 点（返还天赋点）；失败返回 <c>false</c>。</summary>
    public bool TryDeallocate(int slotNumber, string nodeId, PrismBoardContext? prism = null)
    {
        TalentBoardAllocation? allocation = GetSlot(slotNumber);
        if (allocation is null || !allocation.TryDeallocate(nodeId, prism))
        {
            return false;
        }

        for (int i = _history.Count - 1; i >= 0; i--)
        {
            if (_history[i].SlotNumber == slotNumber && _history[i].NodeId == nodeId)
            {
                _history.RemoveAt(i);
                break;
            }
        }

        return true;
    }

    /// <summary>选择指定槽位所在天赋板的核心天赋；失败返回 <c>false</c>。</summary>
    public bool TrySelectCore(int slotNumber, string coreId)
        => GetSlot(slotNumber)?.TrySelectCore(coreId) ?? false;

    /// <summary>取消指定槽位所在天赋板已选中的核心天赋；失败返回 <c>false</c>。</summary>
    public bool TryDeselectCore(int slotNumber, string coreId)
        => GetSlot(slotNumber)?.TryDeselectCore(coreId) ?? false;

    /// <summary>
    /// 把总已用点数裁剪到不超过 <paramref name="totalPoints"/>（角色等级下降时调用）：
    /// 按全局加点顺序 LIFO 撤回最近投入的点数（核心天赋随门槛不足自动清空）。
    /// 返回是否发生了裁剪。
    /// </summary>
    public bool TrimToTotal(int totalPoints)
    {
        bool changed = false;
        int budget = Math.Max(0, totalPoints);
        while (TotalSpent > budget && _history.Count > 0)
        {
            (int slotNumber, _) = _history[^1];
            _history.RemoveAt(_history.Count - 1);
            TalentBoardAllocation? allocation = _slots[slotNumber - 1];
            if (allocation is not null && allocation.TryRemoveLastPoint())
            {
                changed = true;
            }
        }

        return changed;
    }

    /// <summary>清空全部 4 个槽位的天赋板与加点。</summary>
    public void ResetAll()
    {
        Array.Clear(_slots);
        _history.Clear();
    }

    private void ClearHistoryOfSlot(int slotNumber)
    {
        _history.RemoveAll(h => h.SlotNumber == slotNumber);
    }

    private static void ValidateSlot(int slotNumber)
    {
        if (!TalentRules.IsValidSlot(slotNumber))
        {
            throw new ArgumentOutOfRangeException(nameof(slotNumber), slotNumber, $"天赋板槽位编号必须为 1 ~ {TalentRules.SlotCount}。");
        }
    }
}
