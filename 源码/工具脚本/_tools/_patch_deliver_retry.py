# -*- utf-8 -*-
"""v2.4.1：把 DeliverContract 的选址段替换成「读回地点 → 与上次比对 → 重选最多 3 次 → 放弃」。"""
import io

P = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区\Source\随机事件系统\RandomEventQuests.cs"
src = io.open(P, encoding="utf-8", newline="").read()

start_marker = "        try\n        {\n            var journal = player.QuestJournal;\n            var q = QuestClass.CreateQuest(id);"
end_marker = "        catch (Exception ex)\n        {\n            Log.Warning($\"[{XinRandomEventsInit.ModTag}] 委托下发失败（{id}）：{ex.Message}\");\n            return false;\n        }\n    }"

i = src.find(start_marker)
j = src.find(end_marker)
if i < 0 or j < 0:
    raise SystemExit("定位失败 i=%d j=%d" % (i, j))

NEW = '''        try
        {
            var journal = player.QuestJournal;
            Quest q = null;
            string finalId = id;
            string finalTheme = theme;
            float finalDist = float.MaxValue;

            // v2.4.1：原版 SetupPosition 选点后**读回**结果，与「上一次委托地点」比对；
            // 距离 < 50 格视为同一处 ⇒ 换个主题重新创建任务并重选（丢弃上一个实例，绝不先 AddQuest）。
            // 这不是自研选址：不产生任何新候选点，只**否决**与原版结果重复的那一次。
            for (int attempt = 0; attempt < PositionAttempts; attempt++)
            {
                if (attempt > 0)
                {
                    finalTheme = PickThemeExcept(mgr, finalTheme);
                    finalId = ContractQuestId(finalTheme, cap);
                    if (!Available(finalId)) continue;
                    if (FindLive(player, finalId) != null) continue;
                }

                var cand = QuestClass.CreateQuest(finalId);
                if (cand == null) return false;
                cand.OwnerJournal = journal;
                cand.SetupQuestCode();

                List<Vector2> usedPOIs = new List<Vector2>(s_recentContractPOIs);
                if (!cand.SetupPosition(null, player, usedPOIs, -1))
                {
                    if (attempt == PositionAttempts - 1)
                    {
                        Log.Warning($"[{XinRandomEventsInit.ModTag}] 第{day}天 委托原版未选到合适地点，本日不下发（避免留下无位置任务）");
                        return false;
                    }
                    continue;
                }

                Vector3 pos;
                bool hasPos;
                try { hasPos = cand.GetPositionData(out pos, Quest.PositionDataTypes.POIPosition); }
                catch { hasPos = false; }
                if (!hasPos) pos = cand.Position;
                Vector2 cur = new Vector2(pos.x, pos.z);

                if (s_recentContractPOIs.Count > 0)
                {
                    Vector2 prev = s_recentContractPOIs[s_recentContractPOIs.Count - 1];
                    float dist = Vector2.Distance(prev, cur);
                    if (dist < SamePoiDistance)
                    {
                        Log.Out($"[{XinRandomEventsInit.ModTag}] 委托选址第 {attempt + 1} 次重试：上次地点 ({prev.x:0.#},{prev.y:0.#}) 本次 ({cur.x:0.#},{cur.y:0.#}) 距离 {dist:0.#} 格，重选");
                        if (attempt == PositionAttempts - 1)
                        {
                            Log.Warning($"[{XinRandomEventsInit.ModTag}] 第{day}天 连续 {PositionAttempts} 次都选到同一地点，本日不下发（宁可没有委托也不重复）");
                            return false;
                        }
                        continue;   // 丢弃 cand
                    }
                    finalDist = dist;
                }

                q = cand;
                break;
            }

            if (q == null)
            {
                Log.Warning($"[{XinRandomEventsInit.ModTag}] 第{day}天 委托未选出不重复的地点，本日不下发");
                return false;
            }

            journal.AddQuest(q, false);   // notify=false：只进任务列表，不弹「新任务」提示

            // 显示链：与同文件 REQuests 那 5 套委托逐句一致（Tracked 先置，HandleMapObject 才会激活标记）
            q.Tracked = true;
            q.HandleMapObject(Quest.PositionDataTypes.Location, MapObjectClass);
            journal.TrackedQuest = q;

            // 地点写回（保持最近 10 条、同点不重复写）
            Vector2 spot2 = new Vector2(q.Position.x, q.Position.z);
            bool samePoi = false;
            for (int k = 0; k < s_recentContractPOIs.Count; k++)
            {
                if (Vector2.Distance(s_recentContractPOIs[k], spot2) < SamePoiDistance) { samePoi = true; break; }
            }
            if (!samePoi)
            {
                s_recentContractPOIs.Add(spot2);
                if (s_recentContractPOIs.Count > RecentPoiCap) s_recentContractPOIs.RemoveAt(0);
            }
            string prevTheme2 = s_lastTheme;
            s_lastTheme = finalTheme;

            var qc = QuestClass.GetQuest(finalId);
            Log.Out($"[{XinRandomEventsInit.ModTag}] 第{day}天 委托已静默入簿并标注：{finalId}（{(qc != null ? qc.Name : finalId)}，档位上限 {cap}，地点 {q.Position.x:0.#},{q.Position.z:0.#}"
                + (finalDist < float.MaxValue ? $"，与上次地点距离 {finalDist:0.#} 格" : "")
                + $"，选址=原版 SetupPosition，主题 {prevTheme2 ?? "无"} -> {finalTheme}）");
            mgr.DiaryLine(string.Format("[第{0}天] 委托入簿：{1}（{2}）地点 {3},{4}", day, finalId, qc != null ? qc.Name : finalId, (int)q.Position.x, (int)q.Position.z));
            return true;
        }
'''

src = src[:i] + NEW + src[j:]
io.open(P, "w", encoding="utf-8", newline="").write(src)
print("DeliverContract 已替换，新行数:", src.count("\n"))
