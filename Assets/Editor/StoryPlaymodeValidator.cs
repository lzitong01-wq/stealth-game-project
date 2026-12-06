using System.IO;
using System.Text;
using StealthPrototype;
using UnityEditor;
using UnityEngine;

namespace StealthPrototype.EditorTools
{
    [InitializeOnLoad]
    public static class StoryPlaymodeValidator
    {
        public const string KeyRun = "StoryPrototype.RunChecks";
        const string KeyDone = "StoryPrototype.Done";
        const string KeyCode = "StoryPrototype.Code";

        static bool started;
        static bool finished;
        static int phase;
        static float phaseStart;
        static float realStart;
        static int failures;
        static int guideCompletes;
        static StringBuilder log;
        static bool subscribed;

        static StoryPlaymodeValidator()
        {
            EditorApplication.update += OnEditorUpdate;
        }

        static void OnEditorUpdate()
        {
            if (SessionState.GetBool(KeyDone, false) && !EditorApplication.isPlaying)
            {
                int code = SessionState.GetInt(KeyCode, 1);
                SessionState.SetBool(KeyDone, false);
                if (Application.isBatchMode)
                    EditorApplication.Exit(code);
                return;
            }

            if (!SessionState.GetBool(KeyRun, false))
                return;

            if (!EditorApplication.isPlaying || EditorApplication.isPaused)
            {
                if (started && Time.realtimeSinceStartup - realStart > 150f)
                    Finish("Play 模式超时");
                return;
            }

            if (!started)
            {
                started = true;
                phase = 0;
                failures = 0;
                guideCompletes = 0;
                log = new StringBuilder();
                realStart = Time.realtimeSinceStartup;
                phaseStart = Time.time;
                if (!subscribed)
                {
                    StoryDirector.DialogueCompleted += OnCompleted;
                    subscribed = true;
                }

                Note("开始剧情 Play 验收");
            }

            if (Time.realtimeSinceStartup - realStart > 150f)
            {
                Fail("验收超时，停在阶段 " + phase);
                Finish("超时");
                return;
            }

            try
            {
                Step();
            }
            catch (System.Exception error)
            {
                Fail(error.ToString());
                Finish("异常");
            }
        }

        static void OnCompleted(string id)
        {
            if (id == "guide")
                guideCompletes++;
        }

        static void Step()
        {
            OfficeSession session = Object.FindObjectOfType<OfficeSession>();
            StoryDirector director = StoryDirector.Active;
            PrototypePlayerController player = session != null ? session.player : null;
            if (session == null || director == null || player == null)
            {
                Fail("场景缺少 OfficeSession、StoryDirector 或玩家");
                Finish("未就绪");
                return;
            }

            switch (phase)
            {
                case 0:
                    Expect(GameObject.Find("UI Kit Demo") == null, "旧 UI Demo 没有自动盖上画面");
                    Expect(GameObject.Find("NPC_Guide") != null, "大厅有引导 NPC");
                    Expect(GameObject.Find("NPC_Twin2") != null && GameObject.Find("NPC_Twin3") != null, "走廊有两名占位 NPC");
                    Expect(GameObject.Find("Pickup_Badge") != null && GameObject.Find("Pickup_Note") != null, "桌面有工牌和纸条");
                    Teleport(player, new Vector3(-16.2f, 0.02f, -1.55f), Quaternion.LookRotation(Vector3.back), false);
                    session.PressInteract();
                    Expect(session.Subtitle.Contains("2000"), "公告仍可阅读");
                    Expect(!director.LineVisible, "阅读公告不会打开 NPC 对话");
                    Next();
                    break;
                case 1:
                    Teleport(player, new Vector3(12f, 0.02f, 6.35f), Quaternion.LookRotation(Vector3.forward), false);
                    session.PressInteract();
                    Expect(session.Subtitle.Contains("门锁着"), "门锁交互仍走原流程");
                    Next();
                    break;
                case 2:
                    Teleport(player, new Vector3(-12.55f, 0.02f, -0.6f), Quaternion.LookRotation(Vector3.right), false);
                    Next();
                    break;
                case 3:
                    if (Time.time < phaseStart + 0.15f)
                        return;
                    Expect(director.PromptText == "E 对话", "靠近引导 NPC 显示 E 对话");
                    session.PressInteract();
                    Expect(director.LineVisible && director.Speaker == "引导" && director.Body == BodyOf("NPC_Guide", "g1"), "引导第一句");
                    Expect(director.ContinueLabel == "继续", "第一句按钮是继续");
                    Expect(director.BlockerActive, "对话打开时挡住场景点击");
                    Expect(!director.IsCompleted("guide"), "刚开口不算完成");
                    string held = director.Body;
                    session.PressInteract();
                    Expect(director.Body == held && director.LineVisible, "对话期间再次按 E 不会另起交互");
                    director.PressContinue();
                    Expect(director.ItemVisible && director.ItemBanner == "已获得" && director.ItemTitle == "员工守则", "继续后获得员工守则");
                    Expect(director.ItemBody.Contains("第1条") && director.ItemBody.Contains("██公司") && director.ItemBody.Contains("2000年2月29日"), "守则保留原文日期和打码");
                    Expect(director.ItemBody.IndexOf("第1条") < director.ItemBody.IndexOf("第2条")
                        && director.ItemBody.IndexOf("第6条") < director.ItemBody.IndexOf("第7条"), "守则条款顺序未改");
                    Expect(!director.ItemBody.Contains("第8条"), "员工手册分则没有混进守则");
                    Expect(!director.LineVisible, "读文档时对白暂停");
                    Expect(director.Owns("handbook"), "守则已记入本局");
                    director.PressCloseItem();
                    director.PressCloseItem();
                    Expect(!director.ItemVisible && director.LineVisible && director.Body == BodyOf("NPC_Guide", "g3"), "关闭文档只恢复一次，并回到下一句");
                    Expect(director.ContinueLabel == "结束", "最后一句显示结束");
                    Expect(!director.IsCompleted("guide"), "下一句还在时尚未完成");
                    director.PressCloseDialogue();
                    Expect(!director.LineVisible && !director.IsCompleted("guide") && guideCompletes == 0, "主动关闭不记完成");
                    session.PressInteract();
                    director.PressContinue();
                    Expect(director.ItemVisible && director.ItemBanner == "" && director.ItemTitle == "员工守则", "重复播放不再显示已获得");
                    Expect(director.Owns("handbook"), "重复节点没有再次发放");
                    director.PressCloseItem();
                    Expect(director.Body == BodyOf("NPC_Guide", "g3"), "重读后仍回到同一句");
                    director.PressContinue();
                    Expect(!director.LineVisible && director.IsCompleted("guide") && guideCompletes == 1, "点结束才记录引导完成");
                    session.PressInteract();
                    director.PressContinue();
                    director.PressCloseItem();
                    director.PressContinue();
                    Expect(guideCompletes == 1 && director.IsCompleted("guide"), "再次播完不重复累计");
                    Next();
                    break;
                case 4:
                    Teleport(player, new Vector3(-0.35f, 0.02f, 0.55f), Quaternion.LookRotation(Vector3.right), false);
                    Next();
                    break;
                case 5:
                    if (Time.time < phaseStart + 0.15f)
                        return;
                    Expect(director.PromptText == "E 对话", "走廊 NPC 显示 E 对话");
                    session.PressInteract();
                    Expect(director.Speaker == "你" && director.Body == BodyOf("NPC_Twin2", "t1"), "双胞胎对白由玩家开口");
                    director.PressContinue();
                    Expect(director.Speaker == "NPC2" && director.Body == BodyOf("NPC_Twin2", "t2"), "切到 NPC2");
                    director.PressContinue();
                    Expect(director.Speaker == "NPC3" && director.Body == BodyOf("NPC_Twin2", "t3") && director.ContinueLabel == "结束", "切到 NPC3");
                    director.PressContinue();
                    Expect(director.IsCompleted("twins") && !director.LineVisible, "走廊对白正常结束");
                    Next();
                    break;
                case 6:
                    Teleport(player, new Vector3(7.35f, 0.02f, -2.85f), Quaternion.LookRotation(Vector3.back), false);
                    Next();
                    break;
                case 7:
                    if (Time.time < phaseStart + 0.15f)
                        return;
                    Expect(director.PromptText == "E 拾取", "靠近工牌显示拾取提示");
                    session.PressInteract();
                    Expect(director.ItemVisible && director.ItemBanner == "已获得" && director.ItemTitle == "工牌", "领到工牌");
                    Expect(director.ItemBody.Contains("2000年2月29日") && director.ItemBody.Contains("██公司"), "工牌是简短证件信息");
                    director.PressCloseItem();
                    session.PressInteract();
                    Expect(director.ItemBanner == "" && director.ItemTitle == "工牌", "重复靠近工牌不再显示已获得");
                    director.PressCloseItem();
                    Teleport(player, new Vector3(8.7f, 0.02f, -3.2f), Quaternion.LookRotation(Vector3.back), false);
                    Next();
                    break;
                case 8:
                    if (Time.time < phaseStart + 0.15f)
                        return;
                    session.PressInteract();
                    Expect(director.ItemTitle == "纸条" && director.ItemBanner == "已获得" && director.ItemBody == StoryTexts.NoteBody, "纸条使用策划原文");
                    director.PressCloseItem();
                    session.PressInteract();
                    Expect(director.ItemBanner == "" && director.ItemBody == StoryTexts.NoteBody, "纸条重读不重复获得");
                    director.PressCloseItem();
                    Expect(!session.HasRecord && !session.Escaped, "工牌和纸条不是撤离条件");
                    Next();
                    break;
                case 9:
                    session.ResetLevel();
                    Expect(!director.LineVisible && !director.ItemVisible && !director.IsCompleted("guide") && !director.Owns("handbook"), "R 重开清空对话进度和物品");
                    Expect(!StoryDirector.BlocksWorldUse, "重开后不再挡住世界交互");
                    Teleport(player, new Vector3(7.35f, 0.02f, -2.85f), Quaternion.identity, false);
                    Next();
                    break;
                case 10:
                    if (Time.time < phaseStart + 0.15f)
                        return;
                    session.PressInteract();
                    Expect(director.ItemBanner == "已获得" && director.ItemTitle == "工牌", "新一局可以再次领到工牌");
                    director.PressCloseItem();
                    Teleport(player, OfficeLayout.ExitPoint + new Vector3(0f, 0f, -1.2f), Quaternion.LookRotation(Vector3.forward), false);
                    session.PressInteract();
                    Expect(!session.Escaped && session.Subtitle.Contains("尚未取得"), "没拿记录不能撤离");
                    Teleport(player, OfficeLayout.Record + new Vector3(0f, 0f, -1.3f), Quaternion.LookRotation(Vector3.forward), false);
                    session.PressInteract();
                    Expect(session.HasRecord, "异常工位记录仍可拾取");
                    Teleport(player, OfficeLayout.ExitPoint + new Vector3(0f, 0f, -1.2f), Quaternion.LookRotation(Vector3.forward), false);
                    session.PressInteract();
                    Expect(session.Escaped, "拿到记录后可以撤离");
                    Next();
                    break;
                case 11:
                    session.ResetLevel();
                    Teleport(player, new Vector3(12f, 0.02f, -1.35f), Quaternion.LookRotation(Vector3.forward), true);
                    session.PressInteract();
                    Expect(player.IsVaulting || session.Subtitle.Contains("翻过矮柜台"), "下蹲贴柜台按 E 仍然翻越。调试：" + player.VaultDebug);
                    Next();
                    break;
                case 12:
                    session.ResetLevel();
                    EnemyAgent enemy = EnemyRegistry.Find("T2-Main");
                    Expect(enemy != null && EnemyRegistry.Find("T1-Vent") != null, "两类敌人仍在场");
                    if (enemy == null)
                    {
                        Finish("缺少敌人");
                        return;
                    }

                    Time.timeScale = 4f;
                    Vector3 ahead = enemy.transform.position + enemy.transform.forward * 1.45f;
                    ahead.y = 0.02f;
                    Teleport(player, ahead, Quaternion.LookRotation(-enemy.transform.forward), false);
                    Next();
                    break;
                case 13:
                    EnemyAgent watcher = EnemyRegistry.Find("T2-Main");
                    bool engaged = watcher != null && (watcher.State == EnemyBehaviorState.Alert
                        || watcher.State == EnemyBehaviorState.Chase
                        || watcher.State == EnemyBehaviorState.Attack
                        || watcher.State == EnemyBehaviorState.Search);
                    if (!engaged && Time.time < phaseStart + 6f)
                        return;
                    Expect(engaged, "类型 2 仍然会因看见玩家进入警觉或追击，当前 " + (watcher != null ? watcher.StateLabel : "无"));
                    Next();
                    break;
                case 14:
                    if (session.HitCount <= 0 && player.Health >= 3f && Time.time < phaseStart + 6f)
                        return;
                    Expect(session.HitCount > 0 || player.Health < 3f, "类型 2 近战仍然命中玩家");
                    session.ResetLevel();
                    Expect(!director.ItemVisible && !director.LineVisible && !director.IsCompleted("guide"), "受击后重开仍清空剧情界面");
                    Time.timeScale = 1f;
                    Finish(failures == 0 ? "RESULT PASS" : "RESULT FAIL");
                    break;
            }
        }

        static string BodyOf(string npcName, string nodeId)
        {
            GameObject go = GameObject.Find(npcName);
            StoryNpc npc = go != null ? go.GetComponent<StoryNpc>() : null;
            if (npc == null || npc.conversation == null)
                return "";
            StoryNode node = npc.conversation.Find(nodeId);
            return node != null ? node.body : "";
        }

        static void Teleport(PrototypePlayerController player, Vector3 position, Quaternion rotation, bool crouch)
        {
            player.Teleport(position, crouch);
            player.transform.rotation = rotation;
        }

        static void Next()
        {
            phase++;
            phaseStart = Time.time;
        }

        static void Expect(bool condition, string label)
        {
            log.AppendLine((condition ? "PASS  " : "FAIL  ") + label);
            if (!condition)
                failures++;
        }

        static void Fail(string label)
        {
            Expect(false, label);
        }

        static void Note(string label)
        {
            log.AppendLine(label);
        }

        static void Finish(string label)
        {
            if (finished)
                return;
            Note(label);
            Note("阶段 " + phase + "  失败 " + failures);
            finished = true;
            Time.timeScale = 1f;
            string path = Path.Combine(Path.GetDirectoryName(Application.dataPath), "story-check-result.txt");
            File.WriteAllText(path, log != null ? log.ToString() : label, Encoding.UTF8);
            SessionState.SetInt(KeyCode, failures == 0 && label == "RESULT PASS" ? 0 : 1);
            SessionState.SetBool(KeyDone, true);
            SessionState.SetBool(KeyRun, false);
            EditorApplication.isPlaying = false;
        }
    }
}
