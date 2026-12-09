using System.Collections.Generic;
using UnityEngine;

namespace StealthPrototype
{
    public class OfficeDebugHud : MonoBehaviour
    {
        public OfficeSession session;
        public bool visible = true;

        GUIStyle body;
        GUIStyle button;
        GUIStyle prompt;
        bool ready;

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F1))
                visible = !visible;
        }

        void OnGUI()
        {
            if (!Application.isPlaying || session == null)
                return;
            Ensure();
            string vault = session.player != null ? session.player.VaultPrompt : "";
            string interact = "";
            if (string.IsNullOrEmpty(vault) && session.player != null && !session.player.IsDead && !session.player.IsVaulting)
            {
                var nearest = session.FindNearestInteractable();
                if (nearest != null && !string.IsNullOrEmpty(nearest.Prompt))
                    interact = OfficeSession.FormatInteractPrompt(nearest);
            }

            string actionPrompt = !string.IsNullOrEmpty(vault) ? vault : interact;
            if (!visible)
            {
                if (GUI.Button(new Rect(12f, 8f, 92f, 28f), "展开调试", button))
                    visible = true;
                DrawSubtitle(620f);
                DrawVaultPrompt(actionPrompt);
                return;
            }

            GUILayout.BeginArea(new Rect(12f, 8f, 460f, Screen.height - 16f), GUI.skin.box);
            GUILayout.BeginHorizontal();
            GUILayout.Label("行政处夜班", body, GUILayout.ExpandWidth(true));
            if (GUILayout.Button("收起", button, GUILayout.Width(72f), GUILayout.Height(26f)))
                visible = false;
            GUILayout.EndHorizontal();
            GUILayout.Label(session.Objective, body);
            string health = session.player != null && session.player.UsesHealth
                ? "    血 " + session.player.Health.ToString("0")
                : "";
            GUILayout.Label("记录 " + (session.HasRecord ? "已取得" : "未取得")
                + health
                + "    受击 " + session.HitCount, body);
            GUILayout.Label(string.IsNullOrEmpty(actionPrompt)
                ? "E 交互  Ctrl 蹲下  Space 翻滚  1/2/3 选道具  左键/G 用道具  Q 扔杂物  Shift 疾跑  R 重置"
                : actionPrompt, body);
            if (GUILayout.Button("伤害听觉敌人 T1-Vent", button))
                EnemyRegistry.Damage("T1-Vent", 1f, this);
            if (GUILayout.Button("伤害巡逻员甲 T2-Main", button))
                EnemyRegistry.Damage("T2-Main", 1f, this);
            if (GUILayout.Button("重置本关", button))
                session.ResetLevel();

            var enemies = EnemyRegistry.Copy();
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAgent enemy = enemies[i];
                if (enemy == null)
                    continue;
                string sense = enemy.profile != null && enemy.profile.sense == EnemySenseKind.Hearing
                    ? "听觉 " + enemy.profile.hearRadius.ToString("0.0") + " 米"
                    : "视觉 " + (enemy.LastVision.reason == VisionBlockReason.Visible ? "看见" : StealthVision.Describe(enemy.LastVision.reason));
                GUILayout.Label(
                    enemy.TypeId + " / " + enemy.instanceId + "  " + enemy.StateLabel
                    + "  血 " + enemy.Health.ToString("0")
                    + "\n可见计时 " + enemy.VisibleTimer.ToString("0.0")
                    + "  断线索 " + enemy.LostTimer.ToString("0.0")
                    + "  " + sense
                    + "\n线索 " + enemy.ClueLabel
                    + (enemy.HasClue ? "  " + enemy.LastCluePosition.ToString("0.0") : ""),
                    body);
            }

            GUILayout.EndArea();
            DrawSubtitle(480f);
            DrawVaultPrompt(actionPrompt);
        }

        void DrawVaultPrompt(string vault)
        {
            if (string.IsNullOrEmpty(vault))
                return;
            Rect rect = new Rect(Screen.width * 0.5f - 240f, Screen.height - 178f, 480f, 42f);
            GUI.Box(rect, GUIContent.none);
            GUI.Label(rect, vault, prompt);
        }

        void DrawSubtitle(float x)
        {
            if (!string.IsNullOrEmpty(session.Banner))
                GUI.Label(new Rect(x, 16f, 760f, 36f), session.Banner, body);
            if (!string.IsNullOrEmpty(session.Subtitle))
                GUI.Label(new Rect(x, Screen.height - 92f, 900f, 80f), session.Subtitle, body);
        }

        void Ensure()
        {
            if (ready)
                return;
            Font font = Font.CreateDynamicFontFromOSFont(
                new[] { "Microsoft YaHei", "Microsoft YaHei UI", "SimHei", "Arial" },
                16);
            body = new GUIStyle(GUI.skin.label);
            body.font = font;
            body.fontSize = 14;
            body.wordWrap = true;
            body.normal.textColor = Color.white;
            button = new GUIStyle(GUI.skin.button);
            button.font = font;
            button.fontSize = 13;
            prompt = new GUIStyle(GUI.skin.label);
            prompt.font = font;
            prompt.fontSize = 22;
            prompt.alignment = TextAnchor.MiddleCenter;
            prompt.normal.textColor = new Color(0.4f, 0.95f, 1f);
            ready = true;
        }
    }
}
