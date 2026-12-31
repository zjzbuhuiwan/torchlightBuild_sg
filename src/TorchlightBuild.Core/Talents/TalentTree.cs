namespace TorchlightBuild.Core.Talents;

/// <summary>天赋节点类型（与 tlidb 天赋树圆盘的三档类型一致，见 AGENTS.md 7.7）。</summary>
public enum TalentNodeKind
{
    /// <summary>小型天赋（白色圆盘，最多 3 点）。</summary>
    Small,

    /// <summary>中型天赋（蓝紫圆盘，最多 3 点；需要先点满前置的小型天赋）。</summary>
    Medium,

    /// <summary>传奇中型天赋（金色圆盘，最多 1 点；需要先激活前置的节点）。</summary>
    Legendary,
}

/// <summary>天赋树布局与规则常量（与 <c>AGENTS.md</c> 7.7 一致）。</summary>
public static class TalentTreeRules
{
    /// <summary>节点列数（对应刻度 0 / 3 / 6 / 9 / 12 / 15 / 18）。</summary>
    public const int ColumnCount = 7;

    /// <summary>节点行数。</summary>
    public const int RowCount = 5;

    /// <summary>每列的门槛增量：第 k 列需要本板已投入 k × 3 点（0 / 3 / 6 / 9 / 12 / 15 / 18）。</summary>
    public const int PointsPerColumn = 3;

    /// <summary>单个节点可投入的最大点数（小型 / 中型 3 点，传奇中型 1 点）。</summary>
    public const int MaxPointsPerNode = 3;

    /// <summary>核心天赋每组的最少 / 最多数量（三个或四个）。</summary>
    public const int CoreGroupMin = 3;
    public const int CoreGroupMax = 4;

    /// <summary>第 <paramref name="column"/> 列（0 ~ 6）的门槛：本板已投入天赋点达到该值后该列节点才可加点。</summary>
    public static int ColumnThreshold(int column) => column * PointsPerColumn;

    /// <summary>刻度显示值：第 <paramref name="column"/> 列对应 0 / 3 / 6 / 9 / 12 / 15 / 18。</summary>
    public static int TrackLabel(int column) => ColumnThreshold(column);

    /// <summary>类型显示名（tlidb 节点名称）。</summary>
    public static string KindName(TalentNodeKind kind) => kind switch
    {
        TalentNodeKind.Small => "小型天赋",
        TalentNodeKind.Medium => "中型天赋",
        TalentNodeKind.Legendary => "传奇中型天赋",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "未知天赋节点类型。"),
    };

    /// <summary>解析 JSON / 数据里的类型键（small / medium / legendary）。</summary>
    public static TalentNodeKind ParseKind(string? key) => key?.Trim().ToLowerInvariant() switch
    {
        "small" => TalentNodeKind.Small,
        "medium" => TalentNodeKind.Medium,
        "legendary" => TalentNodeKind.Legendary,
        _ => throw new ArgumentException($"未知天赋节点类型：{key}", nameof(key)),
    };

    /// <summary>把 tick 值（0 ~ 6）为 <paramref name="column"/> 的列号；越界抛异常。</summary>
    public static void ValidateColumn(int column)
    {
        if (column < 0 || column >= ColumnCount)
        {
            throw new ArgumentOutOfRangeException(nameof(column), column, $"天赋节点列号必须为 0 ~ {ColumnCount - 1}。");
        }
    }

    /// <summary>校验行号（0 ~ 4）。</summary>
    public static void ValidateRow(int row)
    {
        if (row < 0 || row >= RowCount)
        {
            throw new ArgumentOutOfRangeException(nameof(row), row, $"天赋节点行号必须为 0 ~ {RowCount - 1}。");
        }
    }
}

/// <summary>
/// 天赋树上的一个可加点节点（小型 / 中型 / 传奇中型天赋）。
/// <para>
/// <see cref="Column"/>（0 ~ 6）对应顶部刻度 0 / 3 / 6 / 9 / 12 / 15 / 18；<see cref="RequiredPoints"/> = 该列门槛，
/// 即本板已投入天赋点达到该值后该列节点才可加点。
/// <see cref="PrerequisiteId"/> 为连线左侧的前置节点（小型天赋为 <c>null</c>，中型 / 传奇中型天赋必有一个）：
/// 中型天赋需前置小型天赋加满（3/3）后才能加点；传奇中型天赋需前置节点至少投入 1 点后才能加点。
/// </para>
/// </summary>
public sealed class TalentTreeNode
{
    public TalentTreeNode(
        string id,
        string name,
        TalentNodeKind kind,
        int maxPoints,
        int column,
        int row,
        int requiredPoints,
        string icon,
        string description,
        string? prerequisiteId = null, bool isMirrorOnly = false)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("天赋节点 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"天赋节点 {id} 的名称不能为空。", nameof(name));
        }

        if (maxPoints < 1 || maxPoints > TalentTreeRules.MaxPointsPerNode)
        {
            throw new ArgumentOutOfRangeException(nameof(maxPoints), maxPoints, $"天赋节点最大点数必须为 1 ~ {TalentTreeRules.MaxPointsPerNode}。");
        }

        TalentTreeRules.ValidateColumn(column);
        TalentTreeRules.ValidateRow(row);

        int expected = TalentTreeRules.ColumnThreshold(column);
        if (requiredPoints != expected)
        {
            throw new ArgumentException($"天赋节点 {id} 的门槛应为第 {column} 列的 {expected} 点，实际 {requiredPoints}。", nameof(requiredPoints));
        }

        if (kind == TalentNodeKind.Small && !string.IsNullOrWhiteSpace(prerequisiteId))
        {
            throw new ArgumentException($"小型天赋 {id} 不应有前置节点。", nameof(prerequisiteId));
        }

        if (!isMirrorOnly && kind != TalentNodeKind.Small && string.IsNullOrWhiteSpace(prerequisiteId))
        {
            throw new ArgumentException($"{TalentTreeRules.KindName(kind)} {id} 必须声明前置节点。", nameof(prerequisiteId));
        }

        if (string.IsNullOrWhiteSpace(icon))
        {
            throw new ArgumentException($"天赋节点 {id} 的图标不能为空。", nameof(icon));
        }

        Id = id;
        Name = name;
        Kind = kind;
        MaxPoints = maxPoints;
        Column = column;
        Row = row;
        RequiredPoints = requiredPoints;
        Icon = icon;
        Description = description ?? string.Empty;
        IsMirrorOnly = isMirrorOnly;
        PrerequisiteId = string.IsNullOrWhiteSpace(prerequisiteId) ? null : prerequisiteId;
    }

    /// <summary>节点 id（板内唯一，形如 <c>n-2-0</c> = 第 2 列第 0 行）。</summary>
    public string Id { get; }

    /// <summary>节点名称（tlidb 中为通用名：小型天赋 / 中型天赋 / 传奇中型天赋）。</summary>
    public string Name { get; }

    /// <summary>节点类型。</summary>
    public TalentNodeKind Kind { get; }

    /// <summary>仅在逆像覆盖时存在的空位映射点。</summary>
    public bool IsMirrorOnly { get; }

    /// <summary>该节点可投入的最大点数（3 / 1）。</summary>
    public int MaxPoints { get; }

    /// <summary>列号 0 ~ 6（对应刻度 0 / 3 / 6 / 9 / 12 / 15 / 18）。</summary>
    public int Column { get; }

    /// <summary>行号 0 ~ 4。</summary>
    public int Row { get; }

    /// <summary>本板门槛：本板已投入天赋点达到该值后才可给该节点加点（= 列号 × 3）。</summary>
    public int RequiredPoints { get; }

    /// <summary>节点图标文件名（App 端 <c>Assets/Talents/Nodes</c> 下）。</summary>
    public string Icon { get; }

    /// <summary>节点效果描述（纯文本，按行换行）。</summary>
    public string Description { get; }

    /// <summary>前置节点 id（连线左侧节点；小型天赋为 <c>null</c>）。</summary>
    public string? PrerequisiteId { get; }
}

/// <summary>天赋树上的一个核心天赋（大点）：本板已投入天赋点达到 <see cref="RequiredPoints"/> 后可任选 1 个。</summary>
public sealed class TalentCoreNode
{
    public TalentCoreNode(string id, string name, int requiredPoints, int order, string icon, string description)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            throw new ArgumentException("核心天赋 id 不能为空。", nameof(id));
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException($"核心天赋 {id} 的名称不能为空。", nameof(name));
        }

        if (requiredPoints <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(requiredPoints), requiredPoints, "核心天赋门槛必须大于 0。");
        }

        if (order < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(order), order, "核心天赋组内序号不能为负。");
        }

        if (string.IsNullOrWhiteSpace(icon))
        {
            throw new ArgumentException($"核心天赋 {id} 的图标不能为空。", nameof(icon));
        }

        Id = id;
        Name = name;
        RequiredPoints = requiredPoints;
        Order = order;
        Icon = icon;
        Description = description ?? string.Empty;
    }

    /// <summary>核心天赋 id（形如 <c>c-12-0</c> = 12 点组第 0 个）。</summary>
    public string Id { get; }

    /// <summary>核心天赋名称（如「淘汰」「势大力沉」）。</summary>
    public string Name { get; }

    /// <summary>解锁门槛：本板已投入天赋点达到该值后可选择（12 或 24）。</summary>
    public int RequiredPoints { get; }

    /// <summary>同门槛组内顺序（0 起，与 tlidb 图标从左到右一致）。</summary>
    public int Order { get; }

    /// <summary>图标文件名（App 端 <c>Assets/Talents/Core</c> 下）。</summary>
    public string Icon { get; }

    /// <summary>效果描述（纯文本，按行换行）。</summary>
    public string Description { get; }
}

/// <summary>
/// 天赋树的一条连线：<see cref="PrerequisiteId"/> 是左列的前置节点，<see cref="NodeId"/> 是右列的升级节点。
/// 只有前置 → 升级这一种方向（同一列之间没有连线）。
/// </summary>
public sealed record TalentTreeEdge(string PrerequisiteId, string NodeId);

/// <summary>
/// 一块天赋板的节点树（30 块板各有 1 棵）：节点、前置连线与核心天赋。
/// 数据来自 <c>tools/fetch_tlidb_talent_trees.py</c> 解析 tlidb 天赋板详情页的 SVG，写入 <c>Data/talents.json</c> 的 <c>tree</c> 字段。
/// </summary>
public sealed class TalentTree
{
    private readonly Dictionary<string, TalentTreeNode> _nodeById;
    private readonly Dictionary<string, TalentCoreNode> _coreById;
    private readonly Dictionary<string, List<string>> _dependents;

    public TalentTree(
        IEnumerable<TalentTreeNode> nodes,
        IEnumerable<TalentTreeEdge>? edges,
        IEnumerable<TalentCoreNode>? coreNodes)
    {
        ArgumentNullException.ThrowIfNull(nodes);

        Nodes = nodes.ToList();
        if (Nodes.Count == 0)
        {
            throw new ArgumentException("天赋树至少需要一个节点。", nameof(nodes));
        }

        _nodeById = new Dictionary<string, TalentTreeNode>(StringComparer.Ordinal);
        foreach (TalentTreeNode node in Nodes)
        {
            if (!_nodeById.TryAdd(node.Id, node))
            {
                throw new ArgumentException($"天赋节点 id 重复：{node.Id}", nameof(nodes));
            }
        }

        // 校验前置节点存在且位于更左的列；每个节点最多一个前置
        foreach (TalentTreeNode node in Nodes)
        {
            if (node.PrerequisiteId is null)
            {
                continue;
            }

            if (!_nodeById.TryGetValue(node.PrerequisiteId, out TalentTreeNode? prerequisite))
            {
                throw new ArgumentException($"天赋节点 {node.Id} 的前置节点不存在：{node.PrerequisiteId}", nameof(nodes));
            }

            if (prerequisite.Column >= node.Column)
            {
                throw new ArgumentException($"天赋节点 {node.Id} 的前置节点 {prerequisite.Id} 必须位于更左的列。", nameof(nodes));
            }
        }

        _dependents = Nodes
            .Where(n => n.PrerequisiteId is not null)
            .GroupBy(n => n.PrerequisiteId!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(n => n.Id).ToList(), StringComparer.Ordinal);

        // 连线 = 所有带前置节点的 (前置 → 节点)；若 JSON 另给了连线则校验一致
        var derived = new List<TalentTreeEdge>();
        foreach (TalentTreeNode node in Nodes)
        {
            if (node.PrerequisiteId is not null)
            {
                derived.Add(new TalentTreeEdge(node.PrerequisiteId, node.Id));
            }
        }

        if (edges is not null)
        {
            var given = new HashSet<TalentTreeEdge>();
            foreach (TalentTreeEdge edge in edges)
            {
                if (edge.PrerequisiteId == edge.NodeId)
                {
                    throw new ArgumentException($"天赋连线不能连接自身：{edge.PrerequisiteId}", nameof(edges));
                }

                if (!_nodeById.TryGetValue(edge.PrerequisiteId, out TalentTreeNode? from)
                    || !_nodeById.TryGetValue(edge.NodeId, out TalentTreeNode? to))
                {
                    throw new ArgumentException($"天赋连线引用了不存在的节点：{edge.PrerequisiteId} → {edge.NodeId}", nameof(edges));
                }

                if (from.Column >= to.Column)
                {
                    throw new ArgumentException($"天赋连线必须从左侧前置节点指向右侧升级节点：{edge.PrerequisiteId} → {edge.NodeId}", nameof(edges));
                }

                if (!given.Add(edge))
                {
                    throw new ArgumentException($"天赋连线重复：{edge.PrerequisiteId} → {edge.NodeId}", nameof(edges));
                }
            }

            if (!given.SetEquals(derived))
            {
                throw new ArgumentException("天赋连线与节点的前置关系不一致。", nameof(edges));
            }
        }

        Edges = derived;

        CoreNodes = (coreNodes ?? Enumerable.Empty<TalentCoreNode>())
            .OrderBy(c => c.RequiredPoints)
            .ThenBy(c => c.Order)
            .ToList();
        _coreById = new Dictionary<string, TalentCoreNode>(StringComparer.Ordinal);
        foreach (TalentCoreNode core in CoreNodes)
        {
            if (!_coreById.TryAdd(core.Id, core))
            {
                throw new ArgumentException($"核心天赋 id 重复：{core.Id}", nameof(coreNodes));
            }
        }

        var groups = new List<int>();
        foreach (IGrouping<int, TalentCoreNode> group in CoreNodes.GroupBy(c => c.RequiredPoints))
        {
            int count = group.Count();
            if (count < TalentTreeRules.CoreGroupMin || count > TalentTreeRules.CoreGroupMax)
            {
                throw new ArgumentException($"{group.Key} 点核心天赋组应为 {TalentTreeRules.CoreGroupMin} ~ {TalentTreeRules.CoreGroupMax} 个，实际 {count} 个。", nameof(coreNodes));
            }

            int[] orders = group.Select(c => c.Order).OrderBy(o => o).ToArray();
            if (!orders.SequenceEqual(Enumerable.Range(0, count)))
            {
                throw new ArgumentException($"{group.Key} 点核心天赋组内序号应为 0 ~ {count - 1} 且不重复。", nameof(coreNodes));
            }

            groups.Add(group.Key);
        }

        CoreThresholds = groups;
    }

    /// <summary>全部节点（按列优先、同列按行排列）。</summary>
    public IReadOnlyList<TalentTreeNode> Nodes { get; }

    /// <summary>全部连线（前置 → 升级）。</summary>
    public IReadOnlyList<TalentTreeEdge> Edges { get; }

    /// <summary>全部核心天赋（按门槛升序、组内顺序排列）。</summary>
    public IReadOnlyList<TalentCoreNode> CoreNodes { get; }

    /// <summary>核心天赋门槛分组（升序，如 12 / 24 或仅 24）。</summary>
    public IReadOnlyList<int> CoreThresholds { get; }

    public TalentTreeNode? FindNode(string? id) => id is not null && _nodeById.TryGetValue(id, out TalentTreeNode? node) ? node : null;

    public TalentCoreNode? FindCore(string? id) => id is not null && _coreById.TryGetValue(id, out TalentCoreNode? core) ? core : null;

    /// <summary>某个门槛（12 / 24）对应的核心天赋组（按组内顺序）。</summary>
    public IReadOnlyList<TalentCoreNode> CoreGroup(int requiredPoints)
        => CoreNodes.Where(c => c.RequiredPoints == requiredPoints).OrderBy(c => c.Order).ToList();

    /// <summary>依赖指定节点作为前置的节点 id（右侧连出去的升级节点）。</summary>
    public IReadOnlyList<string> DependentsOf(string nodeId)
        => _dependents.TryGetValue(nodeId, out List<string>? list) ? list : Array.Empty<string>();
}
