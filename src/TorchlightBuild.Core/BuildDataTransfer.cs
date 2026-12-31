using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using TorchlightBuild.Core.Equipment;
using TorchlightBuild.Core.Divinities;
using TorchlightBuild.Core.Heroes;
using TorchlightBuild.Core.PactSpirits;
using TorchlightBuild.Core.Prisms;
using TorchlightBuild.Core.Memories;
using TorchlightBuild.Core.Skills;
using TorchlightBuild.Core.Talents;

namespace TorchlightBuild.Core;

/// <summary>
/// BD 配置导出 / 导入（角色、装备、技能、天赋四类数据）的快照模型与序列化 / 反序列化应用逻辑。
/// <para>
/// 导入时先清空当前 <see cref="BuildState"/> 中这四类的原有数据（追忆词条、装备库与已穿戴槽位、技能栏主/辅技能、4 个天赋板槽位），
/// 再把文件中的配置原地写回既有的 Loadout 实例（保持各页签 ViewModel 持有的引用不变）并触发通知。
/// 非法 JSON 或格式版本不受支持时抛出异常且不修改任何现有数据；单个失效 id 自动跳过并记入警告列表。
/// </para>
/// </summary>
public static class BuildDataTransfer
{
    /// <summary>当前支持的配置文件格式版本。</summary>
    public const int CurrentFormatVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    /// <summary>把 <see cref="BuildState"/> 中的角色、装备、技能、天赋数据导出为快照对象。</summary>
    public static BuildDataSnapshot Capture(BuildState state, string appVersion = "0.1.0")
    {
        ArgumentNullException.ThrowIfNull(state);

        var snapshot = new BuildDataSnapshot
        {
            FormatVersion = CurrentFormatVersion,
            AppVersion = appVersion ?? string.Empty,
            ExportedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
        };

        // ---------- 角色（英雄、等级、已选特性、3 槽追忆） ----------
        snapshot.Character.HeroId = state.SelectedHeroId;
        snapshot.Character.Level = state.Level;
        snapshot.Character.SelectedTraitIds = state.HeroTraits?.SelectedTraitIds.ToList() ?? new List<string>();
        snapshot.Character.Rage = state.Rage;
        snapshot.Character.IsBerserk = state.IsBerserk;
        snapshot.Character.MissingLifePercent = state.MissingLifePercent;
        snapshot.Character.BerserkElapsedSeconds = state.BerserkElapsedSeconds;
        snapshot.Character.RecentRageGained = state.RecentRageGained;
        snapshot.Character.DeflectionStacks = state.DeflectionStacks;
        snapshot.Character.FortitudeStacks = state.FortitudeStacks;
        snapshot.Character.IsStationary = state.IsStationary;
        snapshot.Character.UseManualHeat = state.UseManualHeat;
        snapshot.Character.ManualHeatStacks = state.ManualHeatStacks;
        snapshot.Configuration = new ConfigurationSnapshot
        {
            IsFocusBlessingEnabled = state.IsFocusBlessingEnabled,
            FocusBlessingStacks = state.FocusBlessingStacks,
            IsTenacityBlessingEnabled = state.IsTenacityBlessingEnabled,
            TenacityBlessingStacks = state.TenacityBlessingStacks,
            IsAgilityBlessingEnabled = state.IsAgilityBlessingEnabled,
            AgilityBlessingStacks = state.AgilityBlessingStacks,
            IsDivineGiftEnabled = state.IsDivineGiftEnabled,
            DivineGiftConsumedFocusStacks = state.DivineGiftConsumedFocusStacks,
            IsDamageLuckyEnabled = state.IsDamageLuckyEnabled,
            IsDamageSuperLuckyEnabled = state.IsDamageSuperLuckyEnabled,
            IsMonsterFrostbitten = state.IsMonsterFrostbitten,
            IsMonsterParalyzed = state.IsMonsterParalyzed,
            MonsterParalysisStacks = state.MonsterParalysisStacks,
            MonsterArmor = state.MonsterArmor,
            MonsterResistancePercent = state.MonsterResistancePercent,
            SpellBurstTriggersPerSecond = state.SpellBurstTriggersPerSecond,
            IsNearEnemyCombat = state.IsNearEnemyCombat,
            IsMonsterParalysisControl = state.IsMonsterParalysisControl,
            IsMonsterFrail = state.IsMonsterFrail,
            IsMonsterFireInfiltration = state.IsMonsterFireInfiltration,
            IsMonsterLightningInfiltration = state.IsMonsterLightningInfiltration,
            IsMonsterColdInfiltration = state.IsMonsterColdInfiltration,
            IsCharacterSpellAggression = state.IsCharacterSpellAggression,
            IsCharacterAttackAggression = state.IsCharacterAttackAggression,
            IsCharacterFerocity = state.IsCharacterFerocity,
            IsCharacterProfane = state.IsCharacterProfane,
            IsCharacterTorment = state.IsCharacterTorment,
            IsCharacterFightingWill = state.IsCharacterFightingWill,
            IsCharacterBlur = state.IsCharacterBlur,
            IsCharacterBarrier = state.IsCharacterBarrier,
        };
        foreach (MemoryState memory in state.Memories.All)
        {
            snapshot.Character.Memories.Add(ToMemorySlotSnapshot(memory));
        }

        if (state.Memories.BaseTraitMemory is { } baseTraitMemory)
        {
            snapshot.Character.BaseTraitMemory = ToMemorySlotSnapshot(baseTraitMemory);
        }

        // ---------- 装备（装备库全部实例 + 10 个已穿戴槽位引用） ----------
        foreach (EquipmentInstance item in state.Equipment.Library)
        {
            var itemDto = new EquipmentItemSnapshot
            {
                Key = item.InstanceId,
                Kind = item.IsLegendary ? "legendary" : item.IsVorax ? "vorax" : "normal",
                TypeId = item.IsLegendary ? item.Legendary!.Id : item.IsVorax ? item.VoraxLimb!.Id : item.Definition.Id,
                BaseId = item.ImportedLegendaryBaseId ?? item.Base.Id,
                ItemLevel = item.ItemLevel,
                StitchedLegendaryId = item.StitchedLegendary?.Id,
                StitchedLegendaryTier = item.StitchedLegendary is not null ? item.StitchedLegendaryTier : null,
                RemarkName = item.RemarkName,
            };

            if (item.IsLegendary && item.Legendary is not null)
            {
                for (int i = 0; i < item.Legendary.Entries.Count; i++)
                {
                    itemDto.LegendaryEntryTiers.Add(item.LegendaryEntryTierAt(i));
                    IReadOnlyList<double> rolls = item.LegendaryEntryRollValuesAt(i);
                    itemDto.LegendaryEntryRolls.Add(rolls.Count > 0 ? rolls.ToList() : null);
                    itemDto.LegendaryEntryChoiceIds.Add(item.LegendaryEntryChoiceModifierIdAt(i));
                }
            }

            AppendChoices(itemDto.Affixes, item.BaseAffixes, EquipmentAffixCategory.Base);
            AppendChoices(itemDto.Affixes, item.Prefixes, EquipmentAffixCategory.Prefix);
            AppendChoices(itemDto.Affixes, item.Suffixes, EquipmentAffixCategory.Suffix);
            snapshot.Equipment.Library.Add(itemDto);
        }

        for (int slot = 0; slot < EquipmentLoadout.SlotCount; slot++)
        {
            snapshot.Equipment.Equipped.Add(state.Equipment.GetEquipped(slot)?.InstanceId);
        }

        // ---------- 技能（主动 5 行 + 被动 4 行，主技能 / 等级 / 5 辅助及等级） ----------
        for (int pass = 0; pass < 2; pass++)
        {
            bool isPassive = pass == 1;
            int rowCount = isPassive ? SkillLoadout.PassiveRowCount : SkillLoadout.ActiveRowCount;
            for (int row = 0; row < rowCount; row++)
            {
                var rowDto = new SkillRowSnapshot
                {
                    IsPassive = isPassive,
                    Row = row,
                    SkillId = state.Skills.GetSkill(isPassive, row),
                    Level = state.Skills.GetSkillLevel(isPassive, row),
                };
                for (int s = 0; s < SkillLoadout.SupportSlotCount; s++)
                {
                    string? supportId = state.Skills.GetSupport(isPassive, row, s);
                    rowDto.Supports.Add(supportId is null
                        ? null
                        : new SkillSupportSnapshot
                        {
                            SkillId = supportId,
                            Level = state.Skills.GetSupportLevel(isPassive, row, s),
                        });
                }

                snapshot.Skills.Rows.Add(rowDto);
            }
        }

        // ---------- 天赋（4 槽天赋板 + 节点加点 + 核心天赋） ----------
        for (int slot = 1; slot <= TalentRules.SlotCount; slot++)
        {
            if (state.Talents.GetSlot(slot) is not { } allocation)
            {
                continue;
            }

            var slotDto = new TalentSlotSnapshot
            {
                SlotNumber = slot,
                BoardId = allocation.Board.Id,
            };
            foreach (TalentTreeNode node in allocation.Board.Tree.Nodes)
            {
                int points = allocation.PointsOf(node.Id);
                if (points > 0)
                {
                    slotDto.Nodes.Add(new TalentNodePointSnapshot { NodeId = node.Id, Points = points });
                }
            }

            foreach (TalentCoreNode core in allocation.Board.Tree.CoreNodes)
            {
                if (allocation.IsCoreSelected(core.Id))
                {
                    slotDto.CoreIds.Add(core.Id);
                }
            }

            snapshot.Talents.Slots.Add(slotDto);
        }

        // ---------- 神格棋盘（已放置石板、旋转后形状、词条选择含复制方向） ----------
        snapshot.DivinitySlates = new List<DivinityPlacedSlateSnapshot>();
        foreach (DivinityPlacedSlate placement in state.DivinitySlates.Board.Placements)
        {
            List<DivinityAffixReference?> selections = state.DivinitySlates.GetSelections(placement.InstanceId);
            snapshot.DivinitySlates.Add(new DivinityPlacedSlateSnapshot
            {
                InstanceId = placement.InstanceId,
                Kind = placement.Kind,
                SlateId = placement.SlateId,
                DisplayName = placement.DisplayName,
                Icon = placement.Icon,
                ShapeId = placement.Shape.Id,
                ShapeName = placement.Shape.Name,
                ShapeCells = placement.Shape.Cells.ToList(),
                AnchorRow = placement.AnchorRow,
                AnchorColumn = placement.AnchorColumn,
                EffectLines = placement.EffectLines.ToList(),
                EffectCap = placement.EffectCap,
                CategoryId = placement.CategoryId,
                Selections = selections.Select(r => r is null ? null : new DivinityAffixReferenceSnapshot
                {
                    Id = r.Id,
                    Text = r.Text,
                    TalentKind = r.TalentKind,
                    NetherKind = r.NetherKind,
                    Cap = r.Cap,
                    CoreLevel = r.CoreLevel,
                    CopyDirection = r.CopyDirection,
                    SourceLabel = r.SourceLabel,
                }).ToList(),
            });
        }

        // ---------- 契灵（宠物）槽位、升阶档位与宿命安装 ----------
        snapshot.PactSpirits = new List<PactSpiritSlotSnapshot>();
        foreach (PactSpiritSlot slot in state.PactSpiritLoadout.BattleSlots)
        {
            var slotDto = new PactSpiritSlotSnapshot
            {
                SlotIndex = slot.Index,
                PactSpiritId = slot.PactSpirit?.Id,
                AscensionRank = Math.Clamp(slot.AscensionRank, 0, 3),
                UndeterminedFateId = slot.UndeterminedFate?.Id,
            };
            foreach (KeyValuePair<int, DestinyDefinition> kv in slot.NodeDestinies)
            {
                slotDto.NodeDestinies.Add(new PactSpiritNodeDestinySnapshot { NodeIndex = kv.Key, DestinyId = kv.Value.Id });
            }

            for (int k = 0; k < slot.ExtraFateSlots.Count; k++)
            {
                if (slot.ExtraFateSlots[k] is { } extra)
                {
                    slotDto.ExtraDestinies.Add(new PactSpiritExtraDestinySnapshot { ExtraIndex = k, DestinyId = extra.Id });
                }
            }

            snapshot.PactSpirits.Add(slotDto);
        }

        // ---------- 异度棱镜 / 逆像（含校准孔位与安装位置） ----------
        snapshot.Prisms = new List<PrismInstanceSnapshot>();
        foreach (bool inverse in new[] { false, true })
        {
            if (state.Prisms.Get(inverse) is not { } inst)
            {
                continue;
            }

            snapshot.Prisms.Add(new PrismInstanceSnapshot
            {
                ItemLevel = inst.ImportedItemLevel,
                Plasticity = inst.ImportedPlasticity,
                MirrorEffectPct = inst.ImportedMirrorEffectPct,
                IsInverse = inverse,
                DefinitionId = inst.Definition.Id,
                IsInstalled = inst.IsInstalled,
                BoardSlotNumber = inst.BoardSlotNumber,
                NodeId = inst.NodeId,
                PrismColumn = inst.PrismColumn,
                PrismRow = inst.PrismRow,
                AffixIds = inst.AffixSlots.Select(a => a?.Id).ToList(),
            });
        }

        if (state.TlfExtras.HasValue)
        {
            var retained = state.Equipment.Library.ToDictionary(item => item.InstanceId, item => item.InstanceId);
            snapshot.TlfExtras = RemapExtras(state.TlfExtras, retained);
        }
        return snapshot;
    }

    /// <summary>导出为带缩进、中文不转义的 JSON 文本。</summary>
    public static string Serialize(BuildState state, string appVersion = "0.1.0")
        => JsonSerializer.Serialize(Capture(state, appVersion), JsonOptions);

    /// <summary>解析并校验 JSON 文件内容；格式非法或版本不支持时抛异常（不修改任何 BuildState 数据）。</summary>
    public static BuildDataSnapshot Parse(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            throw new ArgumentException("配置文件内容为空，无法导入。", nameof(json));
        }

        BuildDataSnapshot? snapshot;
        try
        {
            snapshot = JsonSerializer.Deserialize<BuildDataSnapshot>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new ArgumentException($"配置文件不是有效的 JSON：{ex.Message}", nameof(json), ex);
        }

        if (snapshot is null)
        {
            throw new ArgumentException("配置文件内容为空或不是有效的 BD 配置对象。", nameof(json));
        }

        if (snapshot.FormatVersion < 1 || snapshot.FormatVersion > CurrentFormatVersion)
        {
            throw new ArgumentException($"不支持的配置格式版本 {snapshot.FormatVersion}（当前支持 1 ~ {CurrentFormatVersion}）。", nameof(json));
        }

        // 基本结构校验：四个主节点至少存在且集合非 null（JSON 里显式写 null 时兜底）
        snapshot.Character ??= new CharacterSnapshot();
        snapshot.Equipment ??= new EquipmentSnapshot();
        snapshot.Skills ??= new SkillSnapshot();
        snapshot.Talents ??= new TalentSnapshot();
        snapshot.Character.SelectedTraitIds ??= new List<string>();
        snapshot.Character.Memories ??= new List<MemorySlotSnapshot>();
        snapshot.Equipment.Library ??= new List<EquipmentItemSnapshot>();
        snapshot.Equipment.Equipped ??= new List<string?>();
        snapshot.Skills.Rows ??= new List<SkillRowSnapshot>();
        snapshot.Talents.Slots ??= new List<TalentSlotSnapshot>();

        return snapshot;
    }

    /// <summary>解析 JSON 后执行导入（先清空原有四类数据再写入）。</summary>
    public static BuildImportSummary ImportJson(BuildState state, string json, SkillDatabase? skillDb = null)
        => Import(state, Parse(json), skillDb);

    /// <summary>
    /// 导入快照：先清空当前角色（追忆/特性选择/等级）、装备、技能、天赋原有数据，再写入快照数据并发出变更通知。
    /// 所有 Loadout 实例原地修改，保证各页面 ViewModel 引用不失效。
    /// </summary>
    public static BuildImportSummary Import(BuildState state, BuildDataSnapshot snapshot, SkillDatabase? skillDb = null)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(snapshot);

        var warnings = new List<string>();
        HeroDatabase heroDb = HeroDatabase.Default;
        SkillDatabase skillsDb = skillDb ?? SkillDatabase.Default;
        TalentDatabase talentDb = TalentDatabase.Default;
        MemoryAffixLibrary memoryAffixes = MemoryDatabase.Default.Affixes;

        // ==================== 1. 清空原有四类数据 ====================
        state.TlfExtras = null;
        state.Equipment.ClearLibrary();

        for (int pass = 0; pass < 2; pass++)
        {
            bool isPassive = pass == 1;
            int rowCount = isPassive ? SkillLoadout.PassiveRowCount : SkillLoadout.ActiveRowCount;
            for (int row = 0; row < rowCount; row++)
            {
                for (int s = 0; s < SkillLoadout.SupportSlotCount; s++)
                {
                    state.Skills.SetSupport(isPassive, row, s, null);
                }

                // 第 1 主动栏若已设默认技能会自动回填默认技能，下面应用快照时会覆盖
                state.Skills.SetSkill(isPassive, row, null);
            }
        }

        state.Talents.ResetAll();
        bool prismChanged = state.Prisms.Uninstall(false);
        prismChanged |= state.Prisms.Uninstall(true);

        foreach (MemoryState memory in state.Memories.All)
        {
            memory.ClearAffixes();
            memory.SetRevivalAffix(null);
            memory.SetRarity(MemoryRarity.Rare);
        }

        state.Memories.SetBaseTraitMemoryEnabled(false);

        // ==================== 2. 角色：英雄、等级、追忆、特性 ====================
        Hero hero = heroDb.Find(snapshot.Character.HeroId ?? string.Empty)
            ?? heroDb.Find(BuildState.DefaultHeroId)
            ?? heroDb.Heroes[0];
        if (snapshot.Character.HeroId is { Length: > 0 } requestedHeroId && hero.Id != requestedHeroId)
        {
            warnings.Add($"未找到英雄 id「{requestedHeroId}」，已使用默认英雄「{hero.Name}」。");
        }

        int level = snapshot.Character.Level;
        state.Level = level;
        if (level is < BuildState.MinCharacterLevel or > BuildState.MaxCharacterLevel)
        {
            warnings.Add($"角色等级 {level} 超出 1 ~ 100 范围，已重置为 {BuildState.DefaultCharacterLevel}。");
        }

        state.SelectedHeroId = hero.Id;
        state.Rage = snapshot.Character.Rage;
        state.IsBerserk = snapshot.Character.IsBerserk;
        state.MissingLifePercent = snapshot.Character.MissingLifePercent;
        state.BerserkElapsedSeconds = snapshot.Character.BerserkElapsedSeconds;
        state.RecentRageGained = snapshot.Character.RecentRageGained;
        state.DeflectionStacks = snapshot.Character.DeflectionStacks;
        state.FortitudeStacks = snapshot.Character.FortitudeStacks;
        state.IsStationary = snapshot.Character.IsStationary;
        state.UseManualHeat = snapshot.Character.UseManualHeat;
        state.ManualHeatStacks = snapshot.Character.ManualHeatStacks;

        // 追忆（1 / 2 / 3 号槽 + 追忆复苏基础特性追忆 0 号槽）
        foreach (MemorySlotSnapshot memoryDto in snapshot.Character.Memories)
        {
            if (memoryDto.Kind is < 1 or > 3)
            {
                warnings.Add($"追忆槽位编号 {memoryDto.Kind} 无效，已跳过。");
                continue;
            }

            MemoryKind kind = (MemoryKind)memoryDto.Kind;
            ApplyMemorySlot(state.Memories[kind], memoryDto, memoryAffixes, warnings, kind.DisplayName());
        }

        if (snapshot.Character.BaseTraitMemory is { } baseTraitDto)
        {
            state.Memories.SetBaseTraitMemoryEnabled(true);
            ApplyMemorySlot(state.Memories.BaseTraitMemory!, baseTraitDto, memoryAffixes, warnings, "基础特性追忆");
        }

        // 英雄限定的追忆复苏词缀仅对限定英雄及基础特性生效：导入后移除不适用于当前英雄的已选复苏词缀
        foreach (MemoryRevivalAffixDefinition removedRevival in state.Memories.RemoveUnusableRevivalAffixes(hero.Name, hero.TraitName))
        {
            warnings.Add($"追忆复苏词缀「{removedRevival.Name}」仅限 {removedRevival.HeroLimitation} 生效，当前英雄「{hero.Name} · {hero.TraitName}」不可用，已移除。");
        }

        // 特性选择（新实例不含默认点亮，按快照顺序补齐前置后点亮）
        var traitSelection = new HeroTraitSelection(hero, state.Level, state.IsMemoryCarried);
        var desiredTraitIds = new HashSet<string>(snapshot.Character.SelectedTraitIds.Where(id => !string.IsNullOrWhiteSpace(id)), StringComparer.Ordinal);
        for (int pass = 0; pass < 5 && desiredTraitIds.Count > 0; pass++)
        {
            int usedBefore = traitSelection.PointsUsed;
            foreach (HeroTrait trait in hero.Traits)
            {
                if (!trait.IsBase && desiredTraitIds.Contains(trait.Id))
                {
                    traitSelection.Select(trait.Id);
                }
            }

            if (traitSelection.PointsUsed == usedBefore)
            {
                break;
            }
        }

        state.HeroTraits = traitSelection;
        if (HeroDefaultSkills.ResolveSkillId(hero, skillsDb) is { } defaultFirstId)
        {
            state.Skills.SetFirstActiveDefaultSkill(defaultFirstId, applyNow: false);
        }

        // ==================== 3. 技能 ====================
        for (int pass = 0; pass < 2; pass++)
        {
            bool isPassive = pass == 1;
            int rowCount = isPassive ? SkillLoadout.PassiveRowCount : SkillLoadout.ActiveRowCount;
            for (int row = 0; row < rowCount; row++)
            {
                SkillRowSnapshot? rowDto = snapshot.Skills.Rows.FirstOrDefault(r => r.IsPassive == isPassive && r.Row == row);
                string? mainSkillId = null;

                if (rowDto?.SkillId is { Length: > 0 } sid)
                {
                    Skill? skill = skillsDb.Find(sid);
                    SkillKind expectedKind = isPassive ? SkillKind.Passive : SkillKind.Active;
                    if (skill is not null && skill.Kind == expectedKind)
                    {
                        state.Skills.SetSkill(isPassive, row, skill.Id);
                        state.Skills.SetSkillLevel(isPassive, row, Math.Clamp(rowDto.Level, 1, skill.MaxLevel));
                        mainSkillId = skill.Id;
                    }
                    else
                    {
                        warnings.Add($"技能栏第 {row + 1} 行未找到有效{(isPassive ? "被动" : "主动")}技能「{sid}」，已留空/默认。");
                        state.Skills.SetSkill(isPassive, row, null);
                    }
                }

                if (mainSkillId is null && rowDto?.SkillId is null)
                {
                    state.Skills.SetSkill(isPassive, row, null);
                }

                // 该行当前无有效主技能（仅第 1 主动栏可能按规则回填了默认技能，此时继续应用辅助槽）
                if (state.Skills.GetSkill(isPassive, row) is null)
                {
                    for (int s = 0; s < SkillLoadout.SupportSlotCount; s++)
                    {
                        state.Skills.SetSupport(isPassive, row, s, null);
                    }

                    continue;
                }

                for (int s = 0; s < SkillLoadout.SupportSlotCount; s++)
                {
                    SkillSupportSnapshot? supportDto = rowDto?.Supports is { Count: > 0 } list && s < list.Count ? list[s] : null;
                    if (supportDto?.SkillId is not { Length: > 0 } supportId)
                    {
                        state.Skills.SetSupport(isPassive, row, s, null);
                        continue;
                    }

                    Skill? supportSkill = skillsDb.Find(supportId);
                    if (supportSkill is null || supportSkill.Kind != SkillKind.Support)
                    {
                        warnings.Add($"第 {row + 1} 行第 {s + 1} 辅助槽未找到辅助技能「{supportId}」，已跳过。");
                        state.Skills.SetSupport(isPassive, row, s, null);
                        continue;
                    }

                    Skill? mainSkill = state.Skills.GetSkill(isPassive, row) is { Length: > 0 } currentMainId
                        ? skillsDb.Find(currentMainId)
                        : null;
                    if (mainSkill is not null && !SkillSupportRules.CanSupport(mainSkill, supportSkill))
                    {
                        warnings.Add($"第 {row + 1} 行辅助技能「{supportSkill.Name}」不能辅助「{mainSkill.Name}」，已跳过。");
                        state.Skills.SetSupport(isPassive, row, s, null);
                        continue;
                    }

                    if (state.Skills.IsSupportInRow(isPassive, row, supportSkill.Id, s))
                    {
                        warnings.Add($"第 {row + 1} 行重复辅助技能「{supportSkill.Name}」已跳过重复项。");
                        state.Skills.SetSupport(isPassive, row, s, null);
                        continue;
                    }

                    state.Skills.SetSupport(isPassive, row, s, supportSkill.Id);
                    state.Skills.SetSupportLevel(isPassive, row, s, Math.Clamp(supportDto.Level, 1, supportSkill.MaxLevel));
                }
            }
        }

        // 棱镜可能改变节点前置与可投入点数，须在恢复加点前装好。
        if (snapshot.Prisms is not null)
        {
            PrismDatabase prismDb = PrismDatabase.Default;
            foreach (PrismInstanceSnapshot dto in snapshot.Prisms)
            {
                state.Prisms.Remove(dto.IsInverse);
                if (prismDb.FindPrism(dto.DefinitionId) is not { } prismDef || prismDef.IsInverse != dto.IsInverse)
                {
                    warnings.Add($"未找到棱镜定义「{dto.DefinitionId}」，已跳过。");
                    continue;
                }

                var selected = state.Prisms.Select(dto.IsInverse, prismDef);
                selected.ImportedItemLevel = dto.ItemLevel;
                selected.ImportedPlasticity = dto.Plasticity;
                selected.ImportedMirrorEffectPct = dto.MirrorEffectPct?.Clone();
                for (int i = 0; i < dto.AffixIds.Count && i < 3; i++)
                {
                    string? affixId = dto.AffixIds[i];
                    if (!string.IsNullOrWhiteSpace(affixId) && prismDb.FindAffix(affixId) is { } affix)
                    {
                        state.Prisms.SetAffix(dto.IsInverse, (PrismAffixSlot)i, affix);
                    }
                }

                if (dto.IsInstalled && dto.BoardSlotNumber is { } boardNo && !string.IsNullOrWhiteSpace(dto.NodeId))
                {
                    if (!state.Prisms.Install(dto.IsInverse, boardNo, dto.NodeId, dto.PrismColumn, dto.PrismRow))
                    {
                        warnings.Add($"棱镜「{prismDef.Name}」安装到天赋板 {boardNo} 失败（原位置可能已被其他棱镜占用）。");
                    }
                }
            }
        }

        // ==================== 4. 天赋 ====================
        foreach (TalentSlotSnapshot slotDto in snapshot.Talents.Slots)
        {
            int slot = slotDto.SlotNumber;
            if (!TalentRules.IsValidSlot(slot))
            {
                warnings.Add($"天赋槽位 {slot} 无效，已跳过。");
                continue;
            }

            TalentBoard? board = talentDb.Find(slotDto.BoardId ?? string.Empty);
            if (board is null || !talentDb.BoardsForSlot(slot).Any(b => string.Equals(b.Id, board.Id, StringComparison.Ordinal)))
            {
                warnings.Add($"天赋板「{slotDto.BoardId}」不能放入 {slot} 号槽位（或不存在），已留空。");
                continue;
            }


            var desiredPoints = new Dictionary<string, int>(StringComparer.Ordinal);
            if (slotDto.Nodes is not null)
            {
                foreach (TalentNodePointSnapshot nodeDto in slotDto.Nodes)
                {
                    if (!string.IsNullOrEmpty(nodeDto.NodeId) && nodeDto.Points > 0)
                    {
                        desiredPoints[nodeDto.NodeId] = nodeDto.Points;
                    }
                }
            }

            board = RestoreMirrorPositions(board, state.Prisms.GetInstalled(true), slot, desiredPoints);
            TalentBoardAllocation allocation = state.Talents.SetBoard(slot, board);
            PrismBoardContext? prism = state.Prisms.ContextForBoard(slot, allocation.Tree);
            int totalBudget = Math.Max(state.TalentPoints, desiredPoints.Values.Sum());
            for (int pass = 0; pass < 4; pass++)
            {
                bool progressed = false;
                foreach (TalentTreeNode node in board.Tree.Nodes)
                {
                    int want = desiredPoints.TryGetValue(node.Id, out int w) ? w : 0;
                    while (allocation.PointsOf(node.Id) < want)
                    {
                        if (!state.Talents.TryAllocate(slot, node.Id, totalBudget, prism))
                        {
                            break;
                        }

                        progressed = true;
                    }
                }

                if (!progressed)
                {
                    break;
                }
            }

            foreach (TalentTreeNode node in board.Tree.Nodes)
            {
                int want = desiredPoints.TryGetValue(node.Id, out int w) ? w : 0;
                if (allocation.PointsOf(node.Id) != want)
                {
                    warnings.Add($"天赋板「{board.Name}」节点 {node.Name} 加点受前置/点数限制未完全还原（{allocation.PointsOf(node.Id)}/{want}）。");
                }
            }

            if (slotDto.CoreIds is not null)
            {
                foreach (string coreId in slotDto.CoreIds.Where(c => !string.IsNullOrEmpty(c)))
                {
                    if (!state.Talents.TrySelectCore(slot, coreId))
                    {
                        warnings.Add($"天赋板「{board.Name}」核心天赋 {coreId} 未达到选择门槛，已跳过。");
                    }
                }
            }
        }

        // ==================== 5. 装备 ====================
        var instanceIdMap = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (EquipmentItemSnapshot itemDto in snapshot.Equipment.Library)
        {
            EquipmentInstance? instance = CreateEquipmentInstance(state.Equipment, itemDto, warnings);
            if (instance is null)
            {
                continue;
            }

            if (instance.IsLegendary && snapshot.TlfExtras.HasValue && !string.IsNullOrWhiteSpace(itemDto.BaseId))
                instance.ImportedLegendaryBaseId = itemDto.BaseId;

            if (!string.IsNullOrWhiteSpace(itemDto.RemarkName))
            {
                try
                {
                    instance.SetRemarkName(itemDto.RemarkName);
                }
                catch (ArgumentException ex)
                {
                    warnings.Add($"{instance.DefaultDisplayName} 的备注名「{itemDto.RemarkName}」无效，已忽略：{ex.Message}");
                }
            }

            if (instance.IsLegendary && itemDto.LegendaryEntryTiers is not null)
            {
                for (int i = 0; i < itemDto.LegendaryEntryTiers.Count; i++)
                {
                    string tier = itemDto.LegendaryEntryTiers[i];
                    if (tier is "1" or "0")
                    {
                        instance.SetLegendaryEntryTier(i, tier);
                    }
                }
            }

            // 先恢复占位候选池所选词缀（如独行者之靴光环），再恢复 roll 值
            if (instance.IsLegendary && itemDto.LegendaryEntryChoiceIds is not null)
            {
                for (int i = 0; i < itemDto.LegendaryEntryChoiceIds.Count && i < instance.Legendary!.Entries.Count; i++)
                {
                    string? choiceId = itemDto.LegendaryEntryChoiceIds[i];
                    if (string.IsNullOrEmpty(choiceId))
                    {
                        continue;
                    }

                    IReadOnlyList<LegendaryAffixDefinition> options = instance.Legendary.Entries[i].ChoiceOptions;
                    for (int c = 0; c < options.Count; c++)
                    {
                        if (string.Equals(options[c].T1.ModifierId, choiceId, StringComparison.Ordinal))
                        {
                            instance.SetLegendaryEntryChoice(i, c);
                            break;
                        }
                    }
                }
            }

            // roll 值必须在档位恢复之后写入，才能按正确档位的区间上下限钳制
            if (instance.IsLegendary && itemDto.LegendaryEntryRolls is not null)
            {
                for (int i = 0; i < itemDto.LegendaryEntryRolls.Count; i++)
                {
                    if (itemDto.LegendaryEntryRolls[i] is { } rolls)
                    {
                        instance.SetLegendaryEntryRollValues(i, rolls);
                    }
                }
            }

            if (itemDto.Affixes is not null)
            {
                foreach (EquipmentChoiceSnapshot choice in itemDto.Affixes)
                {
                    ApplyEquipmentChoice(instance, choice, warnings);
                }
            }

            if (!string.IsNullOrEmpty(itemDto.Key))
            {
                instanceIdMap[itemDto.Key] = instance.InstanceId;
            }
        }

        state.TlfExtras = RemapExtras(snapshot.TlfExtras, instanceIdMap);
        int equippedCount = 0;
        for (int slot = 0; slot < EquipmentLoadout.SlotCount; slot++)
        {
            string? oldInstanceId = slot < snapshot.Equipment.Equipped.Count ? snapshot.Equipment.Equipped[slot] : null;
            if (oldInstanceId is not null && instanceIdMap.TryGetValue(oldInstanceId, out string? newInstanceId))
            {
                if (state.Equipment.Equip(newInstanceId, slot))
                {
                    equippedCount++;
                }
                else
                {
                    warnings.Add($"{EquipmentLoadout.SlotName(slot)} 的装备穿戴失败（可能受双手武器/部位/渴瘾唯一规则限制）。");
                }
            }
        }

        // ==================== 5.3 神格棋盘 / 契灵与宿命（旧 JSON 无字段时按原逻辑处理） ====================
        if (snapshot.DivinitySlates is not null)
        {
            state.DivinitySlates.Clear();
            foreach (DivinityPlacedSlateSnapshot dto in snapshot.DivinitySlates)
            {
                DivinitySlateShape? shape = DivinitySlateDatabase.Default.FindShape(dto.ShapeId);
                if (shape is null && dto.ShapeCells.Count > 0 && !string.IsNullOrWhiteSpace(dto.ShapeId))
                {
                    shape = new DivinitySlateShape(dto.ShapeId, string.IsNullOrWhiteSpace(dto.ShapeName) ? dto.ShapeId : dto.ShapeName, dto.ShapeCells);
                }

                if (shape is null)
                {
                    warnings.Add($"神格石板「{dto.DisplayName}」形状缺失，已跳过。");
                    continue;
                }

                var request = new DivinitySlatePlacementRequest
                {
                    Kind = dto.Kind,
                    SlateId = dto.SlateId,
                    DisplayName = dto.DisplayName,
                    Icon = dto.Icon,
                    Shape = shape,
                    EffectLines = dto.EffectLines,
                    EffectCap = dto.EffectCap,
                    CategoryId = dto.CategoryId,
                };
                if (!state.DivinitySlates.Board.TryPlace(request, dto.AnchorRow, dto.AnchorColumn, out DivinityPlacedSlate? placed, out string? placeReason)
                    || placed is null)
                {
                    warnings.Add($"神格石板「{dto.DisplayName}」摆放失败：{placeReason}");
                    continue;
                }

                for (int i = 0; i < dto.Selections.Count; i++)
                {
                    DivinityAffixReferenceSnapshot? r = dto.Selections[i];
                    state.DivinitySlates.SetSelection(
                        placed.InstanceId,
                        i,
                        r is null ? null : new DivinityAffixReference(r.Id, r.Text, r.TalentKind, r.NetherKind, r.Cap, r.CoreLevel, r.CopyDirection, r.SourceLabel));
                }
            }
        }

        if (snapshot.PactSpirits is not null)
        {
            state.PactSpiritLoadout.Clear();
            PactSpiritDatabase pactDb = PactSpiritDatabase.Default;
            DestinyDatabase destinyDb = DestinyDatabase.Default;
            foreach (PactSpiritSlotSnapshot dto in snapshot.PactSpirits)
            {
                int slotIndex = dto.SlotIndex is >= 0 and < PactSpiritLoadout.MaxBattleSlots
                    ? dto.SlotIndex
                    : snapshot.PactSpirits.IndexOf(dto);
                if (slotIndex < 0 || slotIndex >= PactSpiritLoadout.MaxBattleSlots)
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(dto.PactSpiritId) || pactDb.Find(dto.PactSpiritId) is not { IsBattle: true } spirit)
                {
                    continue;
                }

                state.PactSpiritLoadout.SetBattle(slotIndex, spirit);
                PactSpiritSlot slot = state.PactSpiritLoadout.BattleSlots[slotIndex];
                slot.AscensionRank = Math.Clamp(dto.AscensionRank, 0, 3);

                if (!string.IsNullOrWhiteSpace(dto.UndeterminedFateId) && destinyDb.Find(dto.UndeterminedFateId) is { } undetermined)
                {
                    state.PactSpiritLoadout.InstallUndeterminedFate(slotIndex, undetermined, out _);
                }

                foreach (PactSpiritNodeDestinySnapshot nd in dto.NodeDestinies)
                {
                    if (destinyDb.Find(nd.DestinyId) is { } destiny)
                    {
                        state.PactSpiritLoadout.InstallNodeDestiny(slotIndex, nd.NodeIndex, destiny, out _);
                    }
                }

                foreach (PactSpiritExtraDestinySnapshot ed in dto.ExtraDestinies)
                {
                    if (destinyDb.Find(ed.DestinyId) is { } extraDestiny)
                    {
                        state.PactSpiritLoadout.InstallExtraDestiny(slotIndex, ed.ExtraIndex, extraDestiny, out _);
                    }
                }
            }
        }

        // ==================== 5.5 配置项快照（旧 JSON 缺失时保持当前默认值，不覆盖） ====================
        ApplyConfigurationSnapshot(state, snapshot.Configuration);

        // ==================== 6. 通知全部订阅者 ====================
        state.NotifyMemoriesChanged();
        state.NotifyHeroTraitsChanged();
        state.NotifyEquipmentChanged();
        state.NotifySkillsChanged();
        state.NotifyTalentsChanged();
        if (prismChanged || snapshot.Talents.Slots.Count > 0 || snapshot.Prisms is not null)
        {
            state.NotifyPrismsChanged();
        }

        if (snapshot.DivinitySlates is not null)
        {
            state.NotifyDivinitySlatesChanged();
        }

        if (snapshot.PactSpirits is not null)
        {
            state.NotifyPactSpiritLoadoutChanged();
        }

        int skillRowsWithMain = Enumerable.Range(0, SkillLoadout.ActiveRowCount).Count(r => state.Skills.GetSkill(false, r) is not null)
            + Enumerable.Range(0, SkillLoadout.PassiveRowCount).Count(r => state.Skills.GetSkill(true, r) is not null);

        int talentBoardCount = Enumerable.Range(1, TalentRules.SlotCount).Count(s => state.Talents.GetSlot(s) is not null);
        return new BuildImportSummary(
            state.Equipment.Library.Count,
            equippedCount,
            skillRowsWithMain,
            talentBoardCount,
            hero,
            state.Level,
            warnings);
    }

    private static void ApplyConfigurationSnapshot(BuildState state, ConfigurationSnapshot? cfg)
    {
        if (cfg is null)
        {
            return;
        }

        if (cfg.IsFocusBlessingEnabled.HasValue) state.IsFocusBlessingEnabled = cfg.IsFocusBlessingEnabled.Value;
        if (cfg.FocusBlessingStacks.HasValue) state.FocusBlessingStacks = cfg.FocusBlessingStacks.Value;
        if (cfg.IsTenacityBlessingEnabled.HasValue) state.IsTenacityBlessingEnabled = cfg.IsTenacityBlessingEnabled.Value;
        if (cfg.TenacityBlessingStacks.HasValue) state.TenacityBlessingStacks = cfg.TenacityBlessingStacks.Value;
        if (cfg.IsAgilityBlessingEnabled.HasValue) state.IsAgilityBlessingEnabled = cfg.IsAgilityBlessingEnabled.Value;
        if (cfg.AgilityBlessingStacks.HasValue) state.AgilityBlessingStacks = cfg.AgilityBlessingStacks.Value;
        if (cfg.IsDivineGiftEnabled.HasValue) state.IsDivineGiftEnabled = cfg.IsDivineGiftEnabled.Value;
        if (cfg.DivineGiftConsumedFocusStacks.HasValue) state.DivineGiftConsumedFocusStacks = cfg.DivineGiftConsumedFocusStacks.Value;
        if (cfg.IsDamageLuckyEnabled.HasValue) state.IsDamageLuckyEnabled = cfg.IsDamageLuckyEnabled.Value;
        if (cfg.IsDamageSuperLuckyEnabled.HasValue) state.IsDamageSuperLuckyEnabled = cfg.IsDamageSuperLuckyEnabled.Value;
        if (cfg.IsMonsterFrostbitten.HasValue) state.IsMonsterFrostbitten = cfg.IsMonsterFrostbitten.Value;
        if (cfg.IsMonsterParalyzed.HasValue) state.IsMonsterParalyzed = cfg.IsMonsterParalyzed.Value;
        if (cfg.MonsterParalysisStacks.HasValue) state.MonsterParalysisStacks = cfg.MonsterParalysisStacks.Value;
        if (cfg.MonsterArmor.HasValue) state.MonsterArmor = cfg.MonsterArmor.Value;
        if (cfg.MonsterResistancePercent.HasValue) state.MonsterResistancePercent = cfg.MonsterResistancePercent.Value;
        if (cfg.SpellBurstTriggersPerSecond.HasValue) state.SpellBurstTriggersPerSecond = cfg.SpellBurstTriggersPerSecond.Value;
        if (cfg.IsNearEnemyCombat.HasValue) state.IsNearEnemyCombat = cfg.IsNearEnemyCombat.Value;
        if (cfg.IsMonsterParalysisControl.HasValue) state.IsMonsterParalysisControl = cfg.IsMonsterParalysisControl.Value;
        if (cfg.IsMonsterFrail.HasValue) state.IsMonsterFrail = cfg.IsMonsterFrail.Value;
        if (cfg.IsMonsterFireInfiltration.HasValue) state.IsMonsterFireInfiltration = cfg.IsMonsterFireInfiltration.Value;
        if (cfg.IsMonsterLightningInfiltration.HasValue) state.IsMonsterLightningInfiltration = cfg.IsMonsterLightningInfiltration.Value;
        if (cfg.IsMonsterColdInfiltration.HasValue) state.IsMonsterColdInfiltration = cfg.IsMonsterColdInfiltration.Value;
        if (cfg.IsCharacterSpellAggression.HasValue) state.IsCharacterSpellAggression = cfg.IsCharacterSpellAggression.Value;
        if (cfg.IsCharacterAttackAggression.HasValue) state.IsCharacterAttackAggression = cfg.IsCharacterAttackAggression.Value;
        if (cfg.IsCharacterFerocity.HasValue) state.IsCharacterFerocity = cfg.IsCharacterFerocity.Value;
        if (cfg.IsCharacterProfane.HasValue) state.IsCharacterProfane = cfg.IsCharacterProfane.Value;
        if (cfg.IsCharacterTorment.HasValue) state.IsCharacterTorment = cfg.IsCharacterTorment.Value;
        if (cfg.IsCharacterFightingWill.HasValue) state.IsCharacterFightingWill = cfg.IsCharacterFightingWill.Value;
        if (cfg.IsCharacterBlur.HasValue) state.IsCharacterBlur = cfg.IsCharacterBlur.Value;
        if (cfg.IsCharacterBarrier.HasValue) state.IsCharacterBarrier = cfg.IsCharacterBarrier.Value;
    }

    private static EquipmentInstance? CreateEquipmentInstance(
        EquipmentLoadout loadout,
        EquipmentItemSnapshot itemDto,
        List<string> warnings)
    {
        try
        {
            switch (itemDto.Kind)
            {
                case "legendary":
                    LegendaryEquipmentDefinition? legendary = LegendaryEquipmentDatabase.Default.Find(itemDto.TypeId ?? string.Empty);
                    if (legendary is null)
                    {
                        warnings.Add($"未找到传奇装备「{itemDto.TypeId}」，已跳过该装备。");
                        return null;
                    }

                    return loadout.AddLegendary(legendary, LegendaryAffixTier.NormalTier);

                case "vorax":
                    VoraxLimbDefinition? limb = VoraxDatabase.Default.FindLimb(itemDto.TypeId);
                    if (limb is null)
                    {
                        warnings.Add($"未找到渴瘾肢体「{itemDto.TypeId}」，已跳过该装备。");
                        return null;
                    }

                    EquipmentInstance vorax = loadout.AddVorax(limb, Math.Clamp(itemDto.ItemLevel, EquipmentInstance.MinItemLevel, EquipmentInstance.MaxItemLevel));
                    if (!string.IsNullOrEmpty(itemDto.StitchedLegendaryId))
                    {
                        LegendaryEquipmentDefinition? stitched = LegendaryEquipmentDatabase.Default.Find(itemDto.StitchedLegendaryId);
                        string tier = itemDto.StitchedLegendaryTier is "0" or "1" ? itemDto.StitchedLegendaryTier : LegendaryAffixTier.NormalTier;
                        if (stitched is null || !vorax.SetStitchedLegendary(stitched, tier))
                        {
                            warnings.Add($"渴瘾装备「{limb.Name}」缝合传奇「{itemDto.StitchedLegendaryId}」不在可缝合清单中，已跳过缝合。");
                        }
                    }

                    return vorax;

                default:
                    if (EquipmentDatabase.Default.Find(itemDto.TypeId ?? string.Empty) is not { } definition)
                    {
                        warnings.Add($"未找到装备类型「{itemDto.TypeId}」，已跳过该装备。");
                        return null;
                    }

                    string? baseId = itemDto.BaseId;
                    if (EquipmentBaseDatabase.Default.Find(baseId ?? string.Empty) is not { } baseDef
                        || !string.Equals(baseDef.TypeId, definition.Id, StringComparison.Ordinal))
                    {
                        baseId = null;
                    }

                    int level = Math.Clamp(itemDto.ItemLevel, EquipmentInstance.MinItemLevel, EquipmentInstance.MaxItemLevel);
                    EquipmentInstance instance = loadout.Add(definition.Id, level, baseId);
                    instance.SetRarity(EquipmentRarity.Crafted);
                    return instance;
            }
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            warnings.Add($"装备「{itemDto.TypeId}」创建失败：{ex.Message}");
            return null;
        }
    }

    private static void ApplyEquipmentChoice(EquipmentInstance instance, EquipmentChoiceSnapshot choice, List<string> warnings)
    {
        if (!Enum.TryParse<EquipmentAffixCategory>(choice.Category, ignoreCase: true, out EquipmentAffixCategory category)
            || category is not (EquipmentAffixCategory.Base or EquipmentAffixCategory.Prefix or EquipmentAffixCategory.Suffix))
        {
            return;
        }

        int slot = choice.Slot;
        int maxSlots = category == EquipmentAffixCategory.Base ? EquipmentInstance.BaseAffixSlotCount : EquipmentInstance.CraftedSlotCount;
        if (slot < 0 || slot >= maxSlots)
        {
            return;
        }

        IReadOnlyList<double>? rolls = choice.RollValues is { Count: > 0 } r ? r.ToList() : null;

        if (choice.AffixId is not { Length: > 0 } affixId)
        {
            return;
        }

        // 渴瘾缝合传奇词缀：通过 StitchedLegendary 放入对应槽位
        if (category is EquipmentAffixCategory.Prefix or EquipmentAffixCategory.Suffix
            && instance.IsVorax
            && instance.StitchedLegendary is { } stitchedLegendary)
        {
            LegendaryAffixDefinition? legendaryAffix = stitchedLegendary.Affixes.FirstOrDefault(la =>
                string.Equals(EquipmentAffixDefinition.ForStitchedLegendary(la, la.T1, category).Id, affixId, StringComparison.Ordinal)
                || string.Equals(EquipmentAffixDefinition.ForStitchedLegendary(la, la.T0, category).Id, affixId, StringComparison.Ordinal));
            if (legendaryAffix is not null)
            {
                string tier = choice.Tier is "0" or "1" ? choice.Tier : instance.StitchedLegendaryTier;
                bool ok = category == EquipmentAffixCategory.Prefix
                    ? instance.SetStitchedPrefix(slot, legendaryAffix, tier, rolls)
                    : instance.SetStitchedSuffix(slot, legendaryAffix, tier, rolls);
                if (!ok)
                {
                    warnings.Add($"{instance.DisplayName} 缝合传奇词缀「{affixId}」放入第 {slot + 1} 槽失败。");
                }

                return;
            }
        }

        EquipmentAffixDefinition? definition = instance.AffixSet?.AllAffixes
            .FirstOrDefault(a => string.Equals(a.Id, affixId, StringComparison.Ordinal) && a.Category == category);
        if (definition is null)
        {
            warnings.Add($"{instance.DisplayName} 未找到词缀「{affixId}」，该槽位已跳过。");
            return;
        }

        switch (category)
        {
            case EquipmentAffixCategory.Base:
                if (instance.SetBaseAffix(slot, definition, rolls) && rolls is not null)
                {
                    instance.SetRollValues(EquipmentAffixCategory.Base, slot, rolls);
                }

                break;
            case EquipmentAffixCategory.Prefix:
                if (!instance.SetPrefix(slot, definition, choice.Tier, rolls)
                    && !instance.SetPrefix(slot, definition, null, rolls))
                {
                    warnings.Add($"{instance.DisplayName} 前缀第 {slot + 1} 槽词缀「{affixId}」放入失败。");
                }

                break;
            case EquipmentAffixCategory.Suffix:
                if (!instance.SetSuffix(slot, definition, choice.Tier, rolls)
                    && !instance.SetSuffix(slot, definition, null, rolls))
                {
                    warnings.Add($"{instance.DisplayName} 后缀第 {slot + 1} 槽词缀「{affixId}」放入失败。");
                }

                break;
        }
    }

    // 逆像能映射到原天赋板的空格。只为存档实际投入且有合法来源的点位创建当前角色的副本。
    private static TalentBoard RestoreMirrorPositions(TalentBoard board, PrismInstance? mirror, int slot,
        IReadOnlyDictionary<string, int> points)
    {
        if (mirror is null || mirror.BoardSlotNumber != slot) return board;
        var tree = board.Tree;
        var nodes = tree.Nodes.ToList();
        foreach (var source in tree.Nodes)
        {
            if (!mirror.RangeShape.Contains(mirror.PrismColumn, mirror.PrismRow, source.Column, source.Row)) continue;
            int column = PrismBoardContext.MirrorColumn(source.Column);
            string id = $"n-{column}-{source.Row}";
            if (!points.ContainsKey(id) || nodes.Any(n => n.Column == column && n.Row == source.Row)) continue;
            nodes.Add(new TalentTreeNode(id, source.Name, source.Kind, source.MaxPoints, column, source.Row,
                TalentTreeRules.ColumnThreshold(column), source.Icon, "逆像映射（仅计点数，效果未计算）",
                isMirrorOnly: true));
        }
        if (nodes.Count == tree.Nodes.Count) return board;
        return new TalentBoard(board.Id, board.Name, board.IsGod, board.GodId, board.GodName, board.Theme,
            board.Relation, board.Summary, board.PrimaryAttribute, board.Tags, board.Flavor, board.Avatar,
            new TalentTree(nodes, tree.Edges, tree.CoreNodes), board.Children);
    }

    // SG 导入会重新生成装备实例 ID，补录词条和底材绑定必须同步迁移。丢弃已删除的实例。
    private static JsonElement? RemapExtras(JsonElement? extras, IReadOnlyDictionary<string, string> keys)
    {
        if (extras is not { ValueKind: JsonValueKind.Object } data) return null;
        if (!data.TryGetProperty("version", out var version) || version.ValueKind != JsonValueKind.Number
            || !version.TryGetInt32(out int number) || number != 1) return data.Clone();
        var root = JsonNode.Parse(data.GetRawText())!.AsObject();
        void Remap(JsonObject? parent, string field)
        {
            if (parent?[field] is not JsonObject original) return;
            var mapped = new JsonObject();
            foreach (var pair in original)
                if (keys.TryGetValue(pair.Key, out string? key))
                    mapped[key] = pair.Value?.DeepClone();
            parent[field] = mapped;
        }
        Remap(root, "bindings");
        Remap(root["inputs"] as JsonObject, "gearDetails");
        return JsonSerializer.SerializeToElement(root);
    }

    private static MemorySlotSnapshot ToMemorySlotSnapshot(MemoryState memory)
        => new()
        {
            Kind = (int)memory.Kind,
            Rarity = memory.Rarity.ToString(),
            BaseAffixId = memory.BaseAffix?.Definition.Id,
            BaseRatio = memory.BaseAffix?.Ratio,
            Inherent = ExportAffixArray(memory.InherentAffixes, MemoryRules.InherentAffixCount),
            Random = ExportAffixArray(memory.RandomAffixes, MemoryRules.RandomAffixCount),
            RevivalAffixId = memory.RevivalAffix?.Id,
            RevivalRollValues = memory.RevivalAffix is null ? null : memory.RevivalAffixRollValues.ToList(),
            BaseAttributeBonus20 = memory.HasBaseAttributeBonus20,
        };

    private static void ApplyMemorySlot(
        MemoryState memory,
        MemorySlotSnapshot memoryDto,
        MemoryAffixLibrary memoryAffixes,
        List<string> warnings,
        string label)
    {
        MemoryRarity rarity = Enum.TryParse<MemoryRarity>(memoryDto.Rarity, ignoreCase: true, out MemoryRarity parsedRarity)
            && Enum.IsDefined(parsedRarity)
            ? parsedRarity
            : MemoryRarity.Rare;
        memory.SetRarity(rarity);

        if (memoryDto.BaseAttributeBonus20)
        {
            if (MemoryRules.CanHaveBaseAttributeBonus(rarity))
            {
                memory.SetBaseAttributeBonus20(true);
            }
            else
            {
                warnings.Add($"追忆「{label}」为 {rarity.DisplayName()} 品质，不可获得 +{MemoryRules.BaseAttributeBonusPercent}% 基础属性加成，已忽略。");
            }
        }

        if (!string.IsNullOrEmpty(memoryDto.BaseAffixId))
        {
            MemoryAffixDefinition? baseDef = memoryAffixes.Find(memoryDto.BaseAffixId);
            if (baseDef is { Slot: MemoryAffixSlot.Base })
            {
                memory.SetBaseAffix(baseDef);
                if (memoryDto.BaseRatio.HasValue)
                {
                    memory.SetAffixRoll(MemoryAffixSlot.Base, 0, memoryDto.BaseRatio.Value);
                }
            }
            else
            {
                warnings.Add($"追忆「{label}」未找到基础词条 {memoryDto.BaseAffixId}，已跳过。");
            }
        }

        ApplyMemoryArray(memory, MemoryAffixSlot.Inherent, memoryDto.Inherent, memoryAffixes, warnings, memory.Kind);
        ApplyMemoryArray(memory, MemoryAffixSlot.Random, memoryDto.Random, memoryAffixes, warnings, memory.Kind);

        if (!string.IsNullOrWhiteSpace(memoryDto.RevivalAffixId))
        {
            MemoryRevivalAffixDefinition? revival = MemoryRevivalDatabase.Default.Find(memoryDto.RevivalAffixId);
            if (revival is null)
            {
                warnings.Add($"追忆「{label}」未找到复苏词缀 {memoryDto.RevivalAffixId}，已跳过。");
            }
            else
            {
                memory.SetRevivalAffix(revival, memoryDto.RevivalRollValues);
            }
        }
    }

    private static void ApplyMemoryArray(
        MemoryState memory,
        MemoryAffixSlot slotType,
        List<MemoryAffixEntrySnapshot?>? entries,
        MemoryAffixLibrary library,
        List<string> warnings,
        MemoryKind kind)
    {
        if (entries is null)
        {
            return;
        }

        int count = slotType == MemoryAffixSlot.Inherent ? MemoryRules.InherentAffixCount : MemoryRules.RandomAffixCount;
        for (int i = 0; i < count && i < entries.Count; i++)
        {
            MemoryAffixEntrySnapshot? entry = entries[i];
            if (entry?.AffixId is not { Length: > 0 } id)
            {
                continue;
            }

            MemoryAffixDefinition? def = library.Find(id);
            if (def is null || def.Slot != slotType)
            {
                warnings.Add($"追忆「{kind.DisplayName()}」{slotType.ShortLabel()}第 {i + 1} 槽词缀 {id} 不存在或类型不符，已跳过。");
                continue;
            }

            // 同一追忆的 2 条固有 + 2 条随机词缀不可出现两条同类型词缀（基础词条不参与）
            string? occupied = memory.FindAffixOccupiedSlotLabel(def, slotType, i);
            if (occupied is not null)
            {
                warnings.Add($"追忆「{kind.DisplayName()}」{slotType.ShortLabel()}第 {i + 1} 槽词缀「{def.Name}」与{occupied}同类型，已跳过。");
                continue;
            }

            if (slotType == MemoryAffixSlot.Inherent)
            {
                memory.SetInherent(i, def, entry.TierIndex, entry.Ratio);
            }
            else
            {
                memory.SetRandom(i, def, entry.TierIndex, entry.Ratio);
            }
        }
    }

    private static List<MemoryAffixEntrySnapshot?> ExportAffixArray(IReadOnlyList<MemoryAffixRef?> source, int count)
    {
        var result = new List<MemoryAffixEntrySnapshot?>(count);
        for (int i = 0; i < count; i++)
        {
            MemoryAffixRef? affix = i < source.Count ? source[i] : null;
            result.Add(affix is null
                ? null
                : new MemoryAffixEntrySnapshot { AffixId = affix.Definition.Id, TierIndex = affix.TierIndex, Ratio = affix.Ratio });
        }

        return result;
    }

    private static void AppendChoices(
        List<EquipmentChoiceSnapshot> target,
        IReadOnlyList<EquipmentAffixChoice?> choices,
        EquipmentAffixCategory category)
    {
        for (int i = 0; i < choices.Count; i++)
        {
            if (choices[i] is { } choice)
            {
                target.Add(new EquipmentChoiceSnapshot
                {
                    Category = category.ToString(),
                    Slot = i,
                    AffixId = choice.Affix.Id,
                    Tier = choice.Tier.Tier,
                    RollValues = choice.RollValues.Count > 0 ? choice.RollValues.ToList() : null,
                });
            }
        }
    }
}

/// <summary>导入完成后的摘要与警告列表（供界面弹窗展示）。</summary>
public sealed record BuildImportSummary(
    int LibraryEquipmentCount,
    int EquippedCount,
    int SkillRowsWithMain,
    int TalentBoardCount,
    Hero Hero,
    int Level,
    IReadOnlyList<string> Warnings);

// ==================== 快照 DTO（public 属性供 System.Text.Json 读写） ====================

public sealed class BuildDataSnapshot
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? TlfExtras { get; set; }

    public int FormatVersion { get; set; } = BuildDataTransfer.CurrentFormatVersion;
    public string? AppVersion { get; set; }
    public string? ExportedAt { get; set; }
    public CharacterSnapshot Character { get; set; } = new();
    public EquipmentSnapshot Equipment { get; set; } = new();
    public SkillSnapshot Skills { get; set; } = new();
    public TalentSnapshot Talents { get; set; } = new();

    /// <summary>配置页战斗状态（祝福勾选与层数、神赐消耗聚能层数、冻伤/麻痹/幸运、近处作战等）；旧模板无此字段时导入不改动配置。</summary>
    public ConfigurationSnapshot? Configuration { get; set; }

    /// <summary>神格棋盘已放置石板与词条选择；为 null（旧模板）时不改动当前棋盘，非 null（含空列表）时清空后恢复。</summary>
    public List<DivinityPlacedSlateSnapshot>? DivinitySlates { get; set; }

    /// <summary>契灵（宠物）3 个战斗槽位、升阶档位与宿命安装；为 null 时不改动当前契灵，非 null 时清空后恢复。</summary>
    public List<PactSpiritSlotSnapshot>? PactSpirits { get; set; }

    /// <summary>异度棱镜 / 逆像实例与校准词缀；为 null 时保持原有导入行为（卸下棱镜），非 null 时恢复。</summary>
    public List<PrismInstanceSnapshot>? Prisms { get; set; }
}

public sealed class DivinityPlacedSlateSnapshot
{
    public string InstanceId { get; set; } = string.Empty;
    public DivinitySlateKind Kind { get; set; }
    public string SlateId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Icon { get; set; } = string.Empty;
    public string ShapeId { get; set; } = string.Empty;
    public string ShapeName { get; set; } = string.Empty;
    public List<DivinityBoardCell> ShapeCells { get; set; } = new();
    public int AnchorRow { get; set; }
    public int AnchorColumn { get; set; }
    public List<string> EffectLines { get; set; } = new();
    public int? EffectCap { get; set; }
    public string CategoryId { get; set; } = string.Empty;
    public List<DivinityAffixReferenceSnapshot?> Selections { get; set; } = new();
}

public sealed class DivinityAffixReferenceSnapshot
{
    public string Id { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public DivinitySlateTalentKind? TalentKind { get; set; }
    public NetherKingDivinityAffixKind? NetherKind { get; set; }
    public int? Cap { get; set; }
    public int? CoreLevel { get; set; }
    public DivinityCopyDirection? CopyDirection { get; set; }
    public string SourceLabel { get; set; } = string.Empty;
}

public sealed class PactSpiritSlotSnapshot
{
    public int SlotIndex { get; set; }
    public string? PactSpiritId { get; set; }
    public int AscensionRank { get; set; } = 3;
    public string? UndeterminedFateId { get; set; }
    public List<PactSpiritNodeDestinySnapshot> NodeDestinies { get; set; } = new();
    public List<PactSpiritExtraDestinySnapshot> ExtraDestinies { get; set; } = new();
}

public sealed class PactSpiritNodeDestinySnapshot
{
    public int NodeIndex { get; set; }
    public string DestinyId { get; set; } = string.Empty;
}

public sealed class PactSpiritExtraDestinySnapshot
{
    /// <summary>扩展命运槽位索引（0 基，对应 ExtraFateSlots 下标）。</summary>
    public int ExtraIndex { get; set; }

    public string DestinyId { get; set; } = string.Empty;
}

public sealed class PrismInstanceSnapshot
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? ItemLevel { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? Plasticity { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? MirrorEffectPct { get; set; }

    public bool IsInverse { get; set; }
    public string DefinitionId { get; set; } = string.Empty;
    public bool IsInstalled { get; set; }
    public int? BoardSlotNumber { get; set; }
    public string? NodeId { get; set; }
    public int PrismColumn { get; set; }
    public int PrismRow { get; set; }
    public List<string?> AffixIds { get; set; } = new();
}

/// <summary>
/// 配置页状态快照：字段全部可空，便于 JSON 只提供部分字段时按字段增量恢复；为 null 的字段不写入 BuildState。
/// </summary>
public sealed class ConfigurationSnapshot
{
    public bool? IsFocusBlessingEnabled { get; set; }
    public int? FocusBlessingStacks { get; set; }
    public bool? IsTenacityBlessingEnabled { get; set; }
    public int? TenacityBlessingStacks { get; set; }
    public bool? IsAgilityBlessingEnabled { get; set; }
    public int? AgilityBlessingStacks { get; set; }
    public bool? IsDivineGiftEnabled { get; set; }
    public int? DivineGiftConsumedFocusStacks { get; set; }
    public bool? IsDamageLuckyEnabled { get; set; }
    public bool? IsDamageSuperLuckyEnabled { get; set; }
    public bool? IsMonsterFrostbitten { get; set; }
    public bool? IsMonsterParalyzed { get; set; }
    public int? MonsterParalysisStacks { get; set; }
    public double? MonsterArmor { get; set; }
    public double? MonsterResistancePercent { get; set; }
    public double? SpellBurstTriggersPerSecond { get; set; }
    public bool? IsNearEnemyCombat { get; set; }
    public bool? IsMonsterParalysisControl { get; set; }
    public bool? IsMonsterFrail { get; set; }
    public bool? IsMonsterFireInfiltration { get; set; }
    public bool? IsMonsterLightningInfiltration { get; set; }
    public bool? IsMonsterColdInfiltration { get; set; }
    public bool? IsCharacterSpellAggression { get; set; }
    public bool? IsCharacterAttackAggression { get; set; }
    public bool? IsCharacterFerocity { get; set; }
    public bool? IsCharacterProfane { get; set; }
    public bool? IsCharacterTorment { get; set; }
    public bool? IsCharacterFightingWill { get; set; }
    public bool? IsCharacterBlur { get; set; }
    public bool? IsCharacterBarrier { get; set; }
}

public sealed class CharacterSnapshot
{
    public string? HeroId { get; set; }
    public int Level { get; set; } = BuildState.DefaultCharacterLevel;
    public List<string> SelectedTraitIds { get; set; } = new();
    public List<MemorySlotSnapshot> Memories { get; set; } = new();

    /// <summary>追忆复苏基础特性追忆（0 号槽；[人造月亮] 词条，缺失表示未启用追忆复苏）。</summary>
    public MemorySlotSnapshot? BaseTraitMemory { get; set; }

    /// <summary>狂人·怒火怒气值（0 ~ 100，默认 100）。</summary>
    public double Rage { get; set; } = BuildState.BaseMaxRage;

    /// <summary>是否处于暴气状态（默认 true）。</summary>
    public bool IsBerserk { get; set; } = true;

    /// <summary>狂人2·怒影：当前已损生命百分比（0 ~ 99）。</summary>
    public double MissingLifePercent { get; set; }

    /// <summary>狂人2·怒影：本次暴气已持续秒数。</summary>
    public double BerserkElapsedSeconds { get; set; }

    /// <summary>狂人2·怒影：最近 4 秒内获得的怒气。</summary>
    public double RecentRageGained { get; set; }

    /// <summary>配置项：当前偏斜层数。</summary>
    public int DeflectionStacks { get; set; }

    /// <summary>配置项：当前强硬层数。</summary>
    public int FortitudeStacks { get; set; }

    /// <summary>配置项：是否停止移动。</summary>
    public bool IsStationary { get; set; }

    /// <summary>配置项·英雄独立变量：是否手动覆盖枪3有效升温层数。</summary>
    public bool UseManualHeat { get; set; }

    /// <summary>配置项·英雄独立变量：手动有效升温层数。</summary>
    public double ManualHeatStacks { get; set; }
}

public sealed class MemorySlotSnapshot
{
    public int Kind { get; set; }
    public string? Rarity { get; set; }
    public string? BaseAffixId { get; set; }
    public double? BaseRatio { get; set; }
    public List<MemoryAffixEntrySnapshot?>? Inherent { get; set; }
    public List<MemoryAffixEntrySnapshot?>? Random { get; set; }

    /// <summary>该追忆装配的追忆复苏词缀 id（对应具体 T 阶的 modifierId）；空表示未装配。</summary>
    public string? RevivalAffixId { get; set; }

    /// <summary>复苏词缀各数值区间的 roll 值（与区间顺序对齐；为空时默认满值）。</summary>
    public List<double>? RevivalRollValues { get; set; }

    /// <summary>稀有 / 至臻追忆概率获得的 +20% 基础属性加成（直接计入该追忆基础词条数值）。</summary>
    public bool BaseAttributeBonus20 { get; set; }
}

public sealed class MemoryAffixEntrySnapshot
{
    public string? AffixId { get; set; }
    public int TierIndex { get; set; }
    public double Ratio { get; set; } = MemoryAffixRef.DefaultRatio;
}

public sealed class EquipmentSnapshot
{
    public List<EquipmentItemSnapshot> Library { get; set; } = new();
    public List<string?> Equipped { get; set; } = new();
}

public sealed class EquipmentItemSnapshot
{
    public string? Key { get; set; }
    public string? Kind { get; set; }
    public string? TypeId { get; set; }
    public string? BaseId { get; set; }
    public int ItemLevel { get; set; } = EquipmentInstance.DefaultItemLevel;
    public List<string> LegendaryEntryTiers { get; set; } = new();
    public List<List<double>?> LegendaryEntryRolls { get; set; } = new();
    public List<string?> LegendaryEntryChoiceIds { get; set; } = new();
    public string? StitchedLegendaryId { get; set; }
    public string? StitchedLegendaryTier { get; set; }
    public string? RemarkName { get; set; }
    public List<EquipmentChoiceSnapshot> Affixes { get; set; } = new();
}

public sealed class EquipmentChoiceSnapshot
{
    public string? Category { get; set; }
    public int Slot { get; set; }
    public string? AffixId { get; set; }
    public string? Tier { get; set; }
    public List<double>? RollValues { get; set; }
}

public sealed class SkillSnapshot
{
    public List<SkillRowSnapshot> Rows { get; set; } = new();
}

public sealed class SkillRowSnapshot
{
    public bool IsPassive { get; set; }
    public int Row { get; set; }
    public string? SkillId { get; set; }
    public int Level { get; set; } = SkillLoadout.DefaultSkillLevel;
    public List<SkillSupportSnapshot?> Supports { get; set; } = new();
}

public sealed class SkillSupportSnapshot
{
    public string? SkillId { get; set; }
    public int Level { get; set; } = SkillLoadout.DefaultSkillLevel;
}

public sealed class TalentSnapshot
{
    public List<TalentSlotSnapshot> Slots { get; set; } = new();
}

public sealed class TalentSlotSnapshot
{
    public int SlotNumber { get; set; }
    public string? BoardId { get; set; }
    public List<TalentNodePointSnapshot> Nodes { get; set; } = new();
    public List<string> CoreIds { get; set; } = new();
}

public sealed class TalentNodePointSnapshot
{
    public string? NodeId { get; set; }
    public int Points { get; set; }
}
