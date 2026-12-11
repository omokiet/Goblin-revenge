using GoblinRevenge.Board;
using GoblinRevenge.Enemies;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoblinRevenge.Rooms
{
    /// <summary>
    /// Bảng điều khiển test trận Boss King (chỉ xuất hiện khi chạy từ Goblin Revenge/Test/Test phòng Boss).
    /// Phím tắt:
    ///   F1 Bất tử · F2 Dừng AI · F3 Sang Phase 2
    ///   F4 Royal Cleave · F5 Sovereign Thrust · F6 Royal Guard · F7 Flame Decree · F8 Execution Leap
    ///   F9 Hồi đầy máu Player · F10 Hạ Boss · F11 Chơi lại trận · F12 Ẩn/hiện bảng
    /// </summary>
    public class BossTestHarness : MonoBehaviour
    {
        private const float PanelWidth = 340f;

        private PlayerController player;
        private bool panelVisible = true;
        private bool phase2Applied;
        private bool bossSeen;
        private float startTime;
        private string lastMessage = string.Empty;
        private float lastMessageUntil;

        private GUIStyle titleStyle;
        private GUIStyle labelStyle;
        private GUIStyle buttonStyle;
        private GUIStyle toggleStyle;

        private void Start()
        {
            startTime = Time.unscaledTime;
            player = FindAnyObjectByType<PlayerController>();
        }

        private void Update()
        {
            if (player == null)
            {
                player = FindAnyObjectByType<PlayerController>();
            }

            if (RoomTestSession.GodMode && player != null && player.currentHP > 0f)
            {
                player.GrantInvulnerability(0.25f);
            }

            KingBoss boss = KingBoss.Active;
            if (boss != null)
            {
                bossSeen = true;
                if (!phase2Applied && RoomTestSession.StartPhase2 && boss.IsAlive && Time.unscaledTime - startTime > 0.5f)
                {
                    phase2Applied = true;
                    boss.DebugEnterPhase2();
                }
            }
        }

        // ---------------------------------------------------------------- Lệnh test

        private void Execute(int command)
        {
            KingBoss boss = KingBoss.Active;
            switch (command)
            {
                case 1:
                    RoomTestSession.GodMode = !RoomTestSession.GodMode;
                    Notify(RoomTestSession.GodMode ? "Bất tử: BẬT" : "Bất tử: TẮT");
                    break;
                case 2:
                    if (boss != null)
                    {
                        boss.DebugAiPaused = !boss.DebugAiPaused;
                        Notify(boss.DebugAiPaused ? "AI Boss: DỪNG (vẫn ra đòn bằng F4–F8)" : "AI Boss: CHẠY");
                    }

                    break;
                case 3:
                    if (boss != null)
                    {
                        boss.DebugEnterPhase2();
                        Notify("Chuyển Boss sang Phase 2");
                    }

                    break;
                case 4:
                    Force(boss, KingBoss.DebugAction.Cleave, "Royal Cleave");
                    break;
                case 5:
                    Force(boss, KingBoss.DebugAction.Thrust, "Sovereign Thrust");
                    break;
                case 6:
                    Force(boss, KingBoss.DebugAction.Guard, "Royal Guard");
                    break;
                case 7:
                    Force(boss, KingBoss.DebugAction.FlameDecree, "Flame Decree");
                    break;
                case 8:
                    Force(boss, KingBoss.DebugAction.ExecutionLeap, "Execution Leap");
                    break;
                case 9:
                    HealPlayer();
                    Notify("Hồi đầy máu Player");
                    break;
                case 10:
                    if (boss != null)
                    {
                        boss.DebugKill();
                        Notify("Hạ Boss");
                    }

                    break;
                case 11:
                    RestartFight();
                    break;
                case 12:
                    panelVisible = !panelVisible;
                    break;
            }
        }

        private void Force(KingBoss boss, KingBoss.DebugAction action, string label)
        {
            if (boss == null)
            {
                Notify("Chưa có Boss trong phòng");
                return;
            }

            Notify(boss.DebugForceAction(action) ? $"Ép đòn: {label}" : "Boss đang bận (chuyển phase / đang nhảy)");
        }

        private void HealPlayer()
        {
            if (player == null)
            {
                return;
            }

            player.currentHP = player.EffectiveMaxHp;
            BoardRunState.SavePlayerHp(player.currentHP, player.EffectiveMaxHp);
        }

        private void RestartFight()
        {
            HealPlayer();
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.buildIndex >= 0)
            {
                SceneManager.LoadScene(scene.buildIndex);
                return;
            }

#if UNITY_EDITOR
            // Scene chưa có trong Build Settings: tải lại theo đường dẫn.
            UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
                scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#endif
        }

        private void Notify(string message)
        {
            lastMessage = message;
            lastMessageUntil = Time.unscaledTime + 2f;
            Debug.Log($"[BossTest] {message}");
        }

        // ---------------------------------------------------------------- Giao diện

        private void OnGUI()
        {
            Event e = Event.current;
            if (e.type == EventType.KeyDown && e.keyCode >= KeyCode.F1 && e.keyCode <= KeyCode.F12)
            {
                Execute(e.keyCode - KeyCode.F1 + 1);
                e.Use();
                return;
            }

            EnsureStyles();
            float scale = Mathf.Max(0.6f, Screen.height / 1080f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            if (!panelVisible)
            {
                GUI.Label(new Rect(14f, 150f, 360f, 30f), "F12: hiện bảng TEST BOSS", labelStyle);
                GUI.matrix = previous;
                return;
            }

            KingBoss boss = KingBoss.Active;
            var area = new Rect(14f, 150f, PanelWidth, 640f);
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 10f, area.y + 8f, area.width - 20f, area.height - 16f));

            GUILayout.Label("TEST PHÒNG BOSS", titleStyle);
            if (boss != null)
            {
                GUILayout.Label($"{boss.DisplayName} · Phase {boss.Phase} · {boss.DebugStateLabel}", labelStyle);
                GUILayout.Label($"HP {Mathf.CeilToInt(boss.CurrentHp)} / {Mathf.CeilToInt(boss.MaxHp)}" +
                                (boss.IsInvulnerable ? "  (bất tử tạm)" : string.Empty), labelStyle);
            }
            else if (bossSeen)
            {
                GUILayout.Label("Boss đã bị hạ – F11 để đánh lại.", labelStyle);
            }
            else if (Time.unscaledTime - startTime > 5f)
            {
                GUILayout.Label("Chưa thấy Boss. Kiểm tra Console; có thể cần chạy\n" +
                                "Goblin Revenge/Rooms/Setup Wave Spawner in Rooms.", labelStyle);
            }
            else
            {
                GUILayout.Label("Đang gọi Boss...", labelStyle);
            }

            if (player != null)
            {
                GUILayout.Label($"Player HP {Mathf.CeilToInt(player.currentHP)} / {Mathf.CeilToInt(player.EffectiveMaxHp)}", labelStyle);
            }

            GUILayout.Space(6f);
            DrawToggle(1, "F1  Bất tử", RoomTestSession.GodMode);
            DrawToggle(2, "F2  Dừng AI Boss", boss != null && boss.DebugAiPaused);
            DrawButton(3, "F3  Sang Phase 2", boss != null && boss.Phase < 2);

            GUILayout.Space(6f);
            GUILayout.Label("Ép Boss ra đòn:", labelStyle);
            DrawButton(4, "F4  Royal Cleave" + (boss != null && boss.Phase >= 2 ? " → Combo" : string.Empty), boss != null);
            DrawButton(5, "F5  Sovereign Thrust", boss != null);
            DrawButton(6, "F6  Royal Guard & Riposte", boss != null);
            DrawButton(7, "F7  Flame Decree" + (boss != null && boss.Phase >= 2 ? " (x3)" : string.Empty), boss != null);
            DrawButton(8, "F8  Execution Leap", boss != null);

            GUILayout.Space(6f);
            DrawButton(9, "F9  Hồi đầy máu Player", player != null);
            DrawButton(10, "F10 Hạ Boss ngay", boss != null && boss.IsAlive);
            DrawButton(11, "F11 Chơi lại trận", true);
            DrawButton(12, "F12 Ẩn bảng", true);

            if (Time.unscaledTime < lastMessageUntil)
            {
                GUILayout.Space(4f);
                GUILayout.Label(lastMessage, labelStyle);
            }

            GUILayout.EndArea();
            GUI.matrix = previous;
        }

        private void DrawButton(int command, string label, bool enabled)
        {
            bool wasEnabled = GUI.enabled;
            GUI.enabled = enabled;
            if (GUILayout.Button(label, buttonStyle))
            {
                Execute(command);
            }

            GUI.enabled = wasEnabled;
        }

        private void DrawToggle(int command, string label, bool value)
        {
            bool next = GUILayout.Toggle(value, " " + label, toggleStyle);
            if (next != value)
            {
                Execute(command);
            }
        }

        private void EnsureStyles()
        {
            if (titleStyle != null)
            {
                return;
            }

            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            titleStyle.normal.textColor = new Color(1f, 0.83f, 0.35f, 1f);
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            labelStyle.normal.textColor = Color.white;
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 16, alignment = TextAnchor.MiddleLeft, fixedHeight = 30f };
            toggleStyle = new GUIStyle(GUI.skin.toggle) { fontSize = 16 };
            toggleStyle.normal.textColor = Color.white;
            toggleStyle.onNormal.textColor = new Color(0.6f, 1f, 0.6f, 1f);
        }
    }
}
