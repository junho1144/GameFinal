using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace VREscape.EditorTools
{
    /// <summary>
    /// 메뉴: VR Escape → 1. Create All Scenes From Current Scene
    /// Camera Rig가 들어있는 현재 씬을 복사해서 MainMenu / Game / Success / Fail 씬을 자동 생성.
    /// </summary>
    public static class VREscapeBuilder
    {
        const string RootFolder = "Assets/VREscape";
        const string MatFolder = RootFolder + "/Materials";
        const string SceneFolder = "Assets/Scenes";
        const string GeneratedRoot = "_VREscape_Generated";
        const string HolsterName = "_VREscape_GunHolster";

        static readonly string[] SceneNames =
            { SceneLoader.MainMenu, SceneLoader.Game, SceneLoader.Success, SceneLoader.Fail };

        // ---------- 맵 치수 (스케치 기준) ----------
        const float RoomHalf = 8f;      // 방 외벽 (방화벽 8개)
        const float ShellHalf = 11f;    // 바깥 복도 벽
        const float WallH = 4f;
        const float WallT = 0.3f;
        const float DoorW = 2.4f;
        const float DoorH = 3f;
        const float DoorOffset = 3.5f;  // 벽 중앙에서 문까지 거리 (벽마다 문 2개)
        const float RailHalf = 5.5f;    // 레일(파란 경로) 사각형
        const float ChamberHalf = 1.8f; // SCP-173 격리실 (내부 방화벽 4개)

        // =====================================================================
        // 메뉴
        // =====================================================================

        [MenuItem("VR Escape/1. Create All Scenes From Current Scene")]
        public static void CreateAllScenes()
        {
            var active = SceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path))
            {
                Dialog("먼저 현재 씬을 저장해주세요 (Ctrl+S).");
                return;
            }
            if (!CheckRig()) return;
            if (!EditorUtility.DisplayDialog("VR Escape",
                    "Assets/Scenes 폴더에 MainMenu, Game, Success, Fail 씬을 만듭니다.\n같은 이름의 씬이 있으면 덮어씁니다. 계속할까요?",
                    "만들기", "취소"))
                return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(RootFolder);
            EnsureFolder(SceneFolder);

            string template = RootFolder + "/_Template.unity";
            AssetDatabase.DeleteAsset(template);
            if (!AssetDatabase.CopyAsset(active.path, template))
            {
                Dialog("현재 씬을 복사하지 못했습니다.");
                return;
            }

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            foreach (var n in SceneNames)
            {
                string dst = $"{SceneFolder}/{n}.unity";
                AssetDatabase.DeleteAsset(dst);
                AssetDatabase.CopyAsset(template, dst);
                var scene = EditorSceneManager.OpenScene(dst, OpenSceneMode.Single);
                BuildFor(n);
                EditorSceneManager.SaveScene(scene);
            }

            AssetDatabase.DeleteAsset(template);
            RegisterScenes();
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene($"{SceneFolder}/{SceneLoader.Game}.unity", OpenSceneMode.Single);
            Dialog("완료! Game 씬이 열렸습니다.\nPlay를 눌러 테스트해보세요.\n(Build Profiles의 씬 목록에 4개 씬이 등록되었습니다)");
        }

        [MenuItem("VR Escape/2. Rebuild Current Scene")]
        public static void RebuildCurrentScene()
        {
            if (!CheckRig()) return;
            var s = SceneManager.GetActiveScene();
            string kind = System.Array.IndexOf(SceneNames, s.name) >= 0 ? s.name : SceneLoader.Game;
            BuildFor(kind);
            EditorSceneManager.MarkSceneDirty(s);
            Dialog($"'{kind}' 구성으로 다시 만들었습니다. Ctrl+S로 저장하세요.");
        }

        [MenuItem("VR Escape/3. Register Scenes In Build Settings")]
        public static void RegisterScenes()
        {
            var list = new List<EditorBuildSettingsScene>();
            foreach (var n in SceneNames)
            {
                string p = $"{SceneFolder}/{n}.unity";
                if (File.Exists(p)) list.Add(new EditorBuildSettingsScene(p, true));
            }
            EditorBuildSettings.scenes = list.ToArray();
        }

        // =====================================================================
        // 공통
        // =====================================================================

        static bool CheckRig()
        {
            if (Object.FindFirstObjectByType<OVRCameraRig>() != null) return true;
            Dialog("씬에 Camera Rig가 없습니다.\nMeta → Tools → Building Blocks에서 Camera Rig와 Controller Tracking을 먼저 추가하세요.");
            return false;
        }

        static void BuildFor(string kind)
        {
            var old = GameObject.Find(GeneratedRoot);
            if (old) Object.DestroyImmediate(old);
            var testCube = GameObject.Find("[BuildingBlock] Cube");
            if (testCube) Object.DestroyImmediate(testCube);

            var rig = Object.FindFirstObjectByType<OVRCameraRig>();
            var oldHolster = rig.transform.Find(HolsterName);
            if (oldHolster) Object.DestroyImmediate(oldHolster.gameObject);
            foreach (var c in rig.GetComponents<RailMover>()) Object.DestroyImmediate(c);
            foreach (var c in rig.GetComponents<VRRayPointer>()) Object.DestroyImmediate(c);

            var mgr = Object.FindFirstObjectByType<OVRManager>();
            if (mgr)
            {
                mgr.trackingOriginType = OVRManager.TrackingOrigin.FloorLevel;
                EditorUtility.SetDirty(mgr);
            }
            rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var root = new GameObject(GeneratedRoot).transform;
            var m = Mats.Create();
            SetupLighting(kind == SceneLoader.Game);

            if (kind == SceneLoader.Game) BuildGame(root, rig, m);
            else BuildMenuScene(root, rig, m, kind);
            ApplyMapTextures(root); // 텍스처 폴더가 있으면 자동 적용
            AddSounds(root);        // 오디오 폴더가 있으면 자동 적용

            EditorUtility.SetDirty(rig);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }

        static void SetupLighting(bool dark = false)
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = dark ? new Color(0.01f, 0.011f, 0.014f) : new Color(0.33f, 0.35f, 0.4f);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l.type != LightType.Directional) continue;
                l.shadows = LightShadows.None; // Quest 성능 + 천장 때문에 실내가 어두워지는 것 방지
                l.intensity = dark ? 0f : 0.9f;
                EditorUtility.SetDirty(l);
            }
        }

        // =====================================================================
        // Game 씬
        // =====================================================================

        static void BuildGame(Transform root, OVRCameraRig rig, Mats m)
        {
            var env = Child(root, "Environment");

            // 바닥 / 천장
            Box("Floor", env, new Vector3(0, -0.1f, 0), new Vector3(60, 0.2f, 60), m.floor);
            var ceiling = Box("Ceiling", env, new Vector3(0, WallH + 0.1f, 0),
                new Vector3(ShellHalf * 2 + 0.6f, 0.2f, ShellHalf * 2 + 0.6f), m.ceiling);
            NoShadow(ceiling);

            // 방 외벽 + 외부 방화벽 8개
            var outer = new List<Firewall>();
            var walls = Child(env, "RoomWalls");
            foreach (var side in new[] { "N", "S", "E", "W" })
                outer.AddRange(WallWithDoors(walls, side, RoomHalf, m.wall, m.outerFirewall));

            // 바깥 복도 벽 (동쪽에 출구)
            var shell = Child(env, "ShellWalls");
            ShellWall(shell, "N", m.wall);
            ShellWall(shell, "S", m.wall);
            ShellWall(shell, "W", m.wall);
            ShellWallEastWithExit(shell, m.wall);
            Box("ExitSign", shell, new Vector3(ShellHalf - WallT / 2 - 0.05f, DoorH + 0.4f, -DoorOffset),
                new Vector3(0.05f, 0.35f, 1.2f), m.exitSign, false);

            // 격리실 + 내부 방화벽 4개
            var chamber = Child(env, "Chamber");
            var inner = new List<Firewall>();
            float t = 0.18f;
            float len = ChamberHalf * 2 + t;
            inner.Add(Panel(chamber, "InnerFirewall_N", new Vector3(0, DoorH / 2, ChamberHalf), new Vector3(len, DoorH, t), m.innerFirewall));
            inner.Add(Panel(chamber, "InnerFirewall_S", new Vector3(0, DoorH / 2, -ChamberHalf), new Vector3(len, DoorH, t), m.innerFirewall));
            inner.Add(Panel(chamber, "InnerFirewall_E", new Vector3(ChamberHalf, DoorH / 2, 0), new Vector3(t, DoorH, len), m.innerFirewall));
            inner.Add(Panel(chamber, "InnerFirewall_W", new Vector3(-ChamberHalf, DoorH / 2, 0), new Vector3(t, DoorH, len), m.innerFirewall));
            Box("ChamberFloorMark", chamber, new Vector3(0, 0.005f, 0), new Vector3(len + 0.6f, 0.01f, len + 0.6f), m.hazard, false);
            Box("ChamberLight", chamber, new Vector3(0, WallH - 0.02f, 0), new Vector3(1.2f, 0.04f, 1.2f), m.lightPanel, false);

            // 레일 (웨이포인트 + 바닥 표시)
            var railRoot = Child(root, "Rail");
            Vector3[] loop =
            {
                new Vector3(RailHalf, 0, -DoorOffset),
                new Vector3(RailHalf, 0, RailHalf),
                new Vector3(-RailHalf, 0, RailHalf),
                new Vector3(-RailHalf, 0, -RailHalf),
                new Vector3(RailHalf, 0, -RailHalf),
            };
            Vector3[] exit =
            {
                new Vector3(RoomHalf + 1.5f, 0, -DoorOffset),
                new Vector3(ShellHalf + 3f, 0, -DoorOffset),
            };
            var loopT = new Transform[loop.Length];
            for (int i = 0; i < loop.Length; i++) loopT[i] = Point(railRoot, $"Loop_{i}", loop[i]);
            var exitT = new Transform[exit.Length];
            for (int i = 0; i < exit.Length; i++) exitT[i] = Point(railRoot, $"Exit_{i}", exit[i]);
            for (int i = 0; i < loop.Length; i++) Strip(railRoot, loop[i], loop[(i + 1) % loop.Length], m.rail);
            Strip(railRoot, loop[0], exit[0], m.rail);
            Strip(railRoot, exit[0], exit[1], m.rail);

            var mover = rig.gameObject.AddComponent<RailMover>();
            mover.loopPoints = loopT;
            mover.exitPoints = exitT;
            rig.transform.position = loop[0];

            // 초록 버튼 3개 (외곽 벽)
            var btnRoot = Child(root, "Buttons");
            float inset = RoomHalf - WallT / 2;
            var buttons = new List<TargetButton>
            {
                MakeButton(btnRoot, "Button_North", new Vector3(0, 2.2f, inset), Vector3.back, m),
                MakeButton(btnRoot, "Button_West", new Vector3(-inset, 2.2f, 0), Vector3.right, m),
                MakeButton(btnRoot, "Button_South", new Vector3(0, 2.2f, -inset), Vector3.forward, m),
            };

            // 구석 배수관 2개 (북서 / 남동) — 둘 중 하나만 맞혀도 됨
            var pipe = MakePipeAt(root, "Pipe", -1f, 1f, m);
            var pipe2 = MakePipeAt(root, "Pipe2", 1f, -1f, m);

            // 화재
            var fireRoot = Child(root, "Fire");
            var fires = new List<ParticleSystem>();
            foreach (var p in FirePositions) fires.Add(MakeFire(fireRoot, p));
            var lights = new List<Light>
            {
                MakeLight(fireRoot, "FireLight_A", new Vector3(-4f, 1.2f, 2f)),
                MakeLight(fireRoot, "FireLight_B", new Vector3(4f, 1.2f, -2f)),
            };
            var fireCtrl = fireRoot.gameObject.AddComponent<FireController>();
            fireCtrl.fires = fires.ToArray();
            fireCtrl.fireLights = lights.ToArray();

            // 물
            var riser = MakeWater(root, m.water);
            pipe.spray = MakeWaterJet(pipe.transform.parent, pipe, riser);
            pipe2.spray = MakeWaterJet(pipe2.transform.parent, pipe2, riser);

            // SCP-173 석상
            var scp = MakeStatue(root, m);

            // 총 + 거치대 (Camera Rig 자식 → 레일을 따라 같이 이동)
            var gun = MakeGun(rig, m);
            MakeLaserFX(root, gun, m);
            MakeHammer(root, m);
            MakeObstacles(root);

            // 안내 문구
            MakeHintCanvas(root);

            // 게임 흐름
            var flow = new GameObject("GameFlow").AddComponent<GameFlowManager>();
            flow.transform.SetParent(root, false);
            flow.rail = mover;
            flow.outerFirewalls = outer.ToArray();
            flow.innerFirewalls = inner.ToArray();
            flow.fire = fireCtrl;
            flow.water = riser;
            flow.pipe = pipe;
            flow.buttons = buttons.ToArray();
            flow.scp = scp;

            SetupAtmosphere(root, flow);
            Selection.activeGameObject = flow.gameObject;
        }

        static List<Firewall> WallWithDoors(Transform parent, string side, float half, Material wallMat, Material doorMat)
        {
            bool alongX = side == "N" || side == "S";
            float sign = (side == "N" || side == "E") ? 1f : -1f;
            float fixedC = sign * half;
            float hw = DoorW / 2;
            float[] doors = { -DoorOffset, DoorOffset };
            float[] cuts = { -half - WallT / 2, doors[0] - hw, doors[0] + hw, doors[1] - hw, doors[1] + hw, half + WallT / 2 };

            for (int i = 0; i < cuts.Length; i += 2)
            {
                float a = cuts[i], b = cuts[i + 1];
                WallPiece(parent, $"Wall_{side}_{i / 2}", alongX, fixedC, (a + b) / 2, b - a, WallH / 2, WallH, wallMat, WallT);
            }

            var list = new List<Firewall>();
            for (int i = 0; i < doors.Length; i++)
            {
                float d = doors[i];
                WallPiece(parent, $"Lintel_{side}_{i}", alongX, fixedC, d, DoorW, DoorH + (WallH - DoorH) / 2, WallH - DoorH, wallMat, WallT);
                var panel = WallPiece(parent, $"OuterFirewall_{side}_{i}", alongX, fixedC, d, DoorW, DoorH / 2, DoorH, doorMat, 0.18f);
                var fw = panel.AddComponent<Firewall>();
                fw.travel = DoorH + 0.05f;
                fw.direction = Vector3.down;
                list.Add(fw);
            }
            return list;
        }

        static void ShellWall(Transform parent, string side, Material mat)
        {
            bool alongX = side == "N" || side == "S";
            float sign = (side == "N" || side == "E") ? 1f : -1f;
            WallPiece(parent, $"Shell_{side}", alongX, sign * ShellHalf, 0, ShellHalf * 2 + WallT, WallH / 2, WallH, mat, WallT);
        }

        static void ShellWallEastWithExit(Transform parent, Material mat)
        {
            float hw = DoorW / 2;
            float a0 = -ShellHalf - WallT / 2, a1 = -DoorOffset - hw;
            float b0 = -DoorOffset + hw, b1 = ShellHalf + WallT / 2;
            WallPiece(parent, "Shell_E_0", false, ShellHalf, (a0 + a1) / 2, a1 - a0, WallH / 2, WallH, mat, WallT);
            WallPiece(parent, "Shell_E_1", false, ShellHalf, (b0 + b1) / 2, b1 - b0, WallH / 2, WallH, mat, WallT);
            WallPiece(parent, "Shell_E_Lintel", false, ShellHalf, -DoorOffset, DoorW, DoorH + (WallH - DoorH) / 2, WallH - DoorH, mat, WallT);
        }

        static GameObject WallPiece(Transform p, string name, bool alongX, float fixedC, float along, float len, float y, float h, Material mat, float thick)
        {
            Vector3 pos = alongX ? new Vector3(along, y, fixedC) : new Vector3(fixedC, y, along);
            Vector3 size = alongX ? new Vector3(len, h, thick) : new Vector3(thick, h, len);
            return Box(name, p, pos, size, mat);
        }

        static Firewall Panel(Transform parent, string name, Vector3 pos, Vector3 size, Material mat)
        {
            var go = Box(name, parent, pos, size, mat);
            var fw = go.AddComponent<Firewall>();
            fw.travel = DoorH + 0.05f;
            fw.direction = Vector3.down;
            return fw;
        }

        static void Strip(Transform parent, Vector3 a, Vector3 b, Material mat)
        {
            Vector3 dir = b - a;
            if (dir.sqrMagnitude < 0.0001f) return;
            var go = Box("RailStrip", parent, (a + b) / 2 + Vector3.up * 0.006f, new Vector3(0.25f, 0.01f, dir.magnitude + 0.25f), mat, false);
            go.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            NoShadow(go);
        }

        /// <summary>방 구석 배수관 (sx, sz = 구석 방향 부호)</summary>
        static BreakablePipe MakePipeAt(Transform root, string name, float sx, float sz, Mats m)
        {
            var pipeRoot = Child(root, name);
            float pc = RoomHalf - WallT / 2 - 0.25f;
            float x = sx * pc, z = sz * pc;
            Cyl("Pipe_Vertical", pipeRoot, new Vector3(x, WallH / 2, z), 0.22f, WallH, m.pipe, Quaternion.identity, false);
            Cyl("Pipe_AlongX", pipeRoot, new Vector3(x - sx * 2.75f, 3.6f, z), 0.12f, 5.5f, m.pipe, Quaternion.Euler(0, 0, 90), false);
            Cyl("Pipe_AlongZ", pipeRoot, new Vector3(x, 3.6f, z - sz * 2.75f), 0.12f, 5.5f, m.pipe, Quaternion.Euler(90, 0, 0), false);
            var valve = Cyl("Valve (Shoot me)", pipeRoot, new Vector3(x, 1.8f, z), ValveRadius, ValveHeight, m.valve, Quaternion.identity, false);
            var valveCol = valve.AddComponent<BoxCollider>();
            valveCol.size = ValveColliderSize;
            var bp = valve.AddComponent<BreakablePipe>();
            bp.valveRenderer = valve.GetComponent<Renderer>();
            bp.brokenMaterial = m.valveBroken;
            return bp;
        }

        // 맞추기 쉽게: 밸브 1.5배, 버튼 1.3배
        const float ValveRadius = 0.45f, ValveHeight = 0.55f;
        static readonly Vector3 ValveColliderSize = new Vector3(1.7f, 2.9f, 1.7f); // 실제 약 1.5 x 0.8 x 1.5 m
        const float ButtonRadius = 0.35f * 1.3f, ButtonHeight = 0.1f * 1.3f;
        static readonly Vector3 ButtonPlateScale = new Vector3(1.1f * 1.3f, 1.1f * 1.3f, 0.05f);

        static TargetButton MakeButton(Transform parent, string name, Vector3 pos, Vector3 normal, Mats m)
        {
            var group = Child(parent, name);
            var plate = Box("Backplate", group, pos + normal * 0.02f, Vector3.one, m.plate, false);
            plate.transform.rotation = Quaternion.LookRotation(-normal, Vector3.up);
            plate.transform.localScale = ButtonPlateScale;

            var btn = Cyl("GreenButton", group, pos + normal * 0.07f, ButtonRadius, ButtonHeight, m.buttonIdle,
                Quaternion.FromToRotation(Vector3.up, normal), false);
            var col = btn.AddComponent<BoxCollider>();
            col.size = new Vector3(1.3f, 4f, 1.3f); // 맞추기 쉽게 판정을 넉넉하게
            var tb = btn.AddComponent<TargetButton>();
            tb.rend = btn.GetComponent<Renderer>();
            tb.idleMaterial = m.buttonIdle;
            tb.armedMaterial = m.buttonArmed;
            tb.pressedMaterial = m.buttonPressed;
            return tb;
        }

        // ---------- SCP-173 외부 모델 ----------
        const string StatueModelFolder = RootFolder + "/Models/SCP173";
        const float StatueHeight = 2.3f;
        const float StatueGlow = 0.5f; // 석상 밝기 (0 = 조명만, 1 = 원본 밝기)

        [MenuItem("VR Escape/4. Apply SCP-173 Model (Assets-VREscape-Models-SCP173)")]
        public static void ApplyStatueModelMenu()
        {
            var model = FindStatueModel();
            if (model == null)
            {
                Dialog($"모델을 찾지 못했습니다.\n{StatueModelFolder} 폴더에 FBX 파일을 넣어주세요.");
                return;
            }
            var ctrl = Object.FindFirstObjectByType<SCP173Controller>();
            if (ctrl == null)
            {
                Dialog("현재 씬에 Statue_SCP173이 없습니다. Game 씬을 열고 다시 실행하세요.");
                return;
            }
            AttachStatueModel(ctrl, model);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = ctrl.gameObject;
            Dialog("SCP-173 모델을 적용했습니다.\n모델이 뒤를 보고 있으면 Statue_SCP173 아래 'Model'의 Rotation Y를 180으로 바꾸세요.\nCtrl+S로 저장하세요.");
        }

        // ---------- SCP-173 2D 이미지 (빌보드) ----------
        const string StatueImageFolder = RootFolder + "/Models/SCP173_Image";

        [MenuItem("VR Escape/5. Apply SCP-173 Image (Assets-VREscape-Models-SCP173_Image)")]
        public static void ApplyStatueImageMenu()
        {
            var tex = FindStatueImage();
            if (tex == null)
            {
                Dialog($"이미지를 찾지 못했습니다.\n{StatueImageFolder} 폴더에 PNG 파일을 넣어주세요.");
                return;
            }
            var ctrl = Object.FindFirstObjectByType<SCP173Controller>();
            if (ctrl == null)
            {
                Dialog("현재 씬에 Statue_SCP173이 없습니다. Game 씬을 열고 다시 실행하세요.");
                return;
            }
            AttachStatueImage(ctrl, tex);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Selection.activeGameObject = ctrl.gameObject;
            Dialog("SCP-173 이미지를 적용했습니다. 항상 플레이어를 바라봅니다.\nCtrl+S로 저장하세요.");
        }

        const string SoftImagePath = RootFolder + "/Models/SCP173_Soft/Statue_Soft.png";

        static Texture2D LoadSoftImage()
        {
            var ti = AssetImporter.GetAtPath(SoftImagePath) as TextureImporter;
            if (ti == null) return null;
            if (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp)
            {
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(SoftImagePath);
        }

        static Texture2D FindStatueImage()
        {
            if (!AssetDatabase.IsValidFolder(StatueImageFolder)) return null;
            var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { StatueImageFolder });
            if (guids.Length == 0) return null;
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);

            // 투명 배경이 제대로 나오도록 임포트 설정
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti != null && (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp || ti.npotScale != TextureImporterNPOTScale.None))
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static void AttachStatueImage(SCP173Controller ctrl, Texture2D tex)
        {
            var s = ctrl.transform;
            for (int i = s.childCount - 1; i >= 0; i--)
            {
                var c = s.GetChild(i);
                if (c.name != "LookTarget") Object.DestroyImmediate(c.gameObject);
            }

            // 머티리얼: 조명을 받는 Lit + 알파 컷아웃 + 양면
            EnsureFolder(MatFolder);
            var mat = GetOrCreate("SCP173_Billboard", FindShader("Universal Render Pipeline/Lit"));
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0f);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_AlphaClip", 1f);
            mat.SetFloat("_Cutoff", 0.5f);
            mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Cull", 0f);
            // 어두운 곳에서도 보이도록 이미지 자체를 은은하게 발광
            mat.EnableKeyword("_EMISSION");
            mat.SetTexture("_EmissionMap", tex);
            mat.SetColor("_EmissionColor", new Color(StatueGlow, StatueGlow, StatueGlow));
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(mat);

            float h = StatueHeight;
            float w = h * tex.width / Mathf.Max(1f, tex.height);

            var quad = Prim(PrimitiveType.Quad, "Billboard", s, new Vector3(0, h / 2f, 0), new Vector3(w, h, 1f), mat);
            var r = quad.GetComponent<Renderer>();
            r.shadowCastingMode = ShadowCastingMode.Off;
            quad.AddComponent<Billboard>();

            // 점프스케어 완화 모드용 이미지
            var oldSkin = s.GetComponent<StatueSkin>();
            if (oldSkin) Object.DestroyImmediate(oldSkin);
            var softTex = LoadSoftImage();
            if (softTex != null)
            {
                var softMat = GetOrCreate("SCP173_Billboard_Soft", FindShader("Universal Render Pipeline/Lit"));
                softMat.SetTexture("_BaseMap", softTex);
                softMat.SetColor("_BaseColor", Color.white);
                softMat.SetFloat("_Smoothness", 0f);
                softMat.SetFloat("_AlphaClip", 1f);
                softMat.SetFloat("_Cutoff", 0.5f);
                softMat.EnableKeyword("_ALPHATEST_ON");
                softMat.SetFloat("_Cull", 0f);
                softMat.EnableKeyword("_EMISSION");
                softMat.SetTexture("_EmissionMap", softTex);
                softMat.SetColor("_EmissionColor", new Color(0.7f, 0.7f, 0.7f));
                softMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; // 없으면 발광이 꺼져 검게 보임
                softMat.renderQueue = (int)RenderQueue.AlphaTest;
                EditorUtility.SetDirty(softMat);
                var skin = s.gameObject.AddComponent<StatueSkin>();
                skin.target = r;
                skin.softMaterial = softMat;
                skin.softWidth = h * softTex.width / Mathf.Max(1f, softTex.height);
                skin.scrapeSound = ctrl.scrapeSound;
            }

            var box = s.GetComponent<BoxCollider>();
            if (box == null) box = s.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0, h / 2f, 0);
            box.size = new Vector3(w * 0.8f, h, w * 0.8f);

            var look = s.Find("LookTarget");
            if (look == null)
            {
                look = new GameObject("LookTarget").transform;
                look.SetParent(s, false);
            }
            look.localPosition = new Vector3(0, h * 0.75f, 0);
            ctrl.lookTarget = look;

            EditorUtility.SetDirty(box);
            EditorUtility.SetDirty(ctrl);
        }

        static GameObject FindStatueModel()
        {
            if (!AssetDatabase.IsValidFolder(StatueModelFolder)) return null;
            var guids = AssetDatabase.FindAssets("t:Model", new[] { StatueModelFolder });
            if (guids.Length == 0) guids = AssetDatabase.FindAssets("t:Prefab", new[] { StatueModelFolder });
            if (guids.Length == 0) return null;
            return AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guids[0]));
        }

        static void AttachStatueModel(SCP173Controller ctrl, GameObject modelAsset)
        {
            var s = ctrl.transform;

            // 기존 도형/모델 제거 (LookTarget만 남김)
            for (int i = s.childCount - 1; i >= 0; i--)
            {
                var c = s.GetChild(i);
                if (c.name != "LookTarget") Object.DestroyImmediate(c.gameObject);
            }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, s);
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Model";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            foreach (var col in inst.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);

            var rends = inst.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) return;

            // 높이를 StatueHeight로 맞추고, 바닥에 세우고, 중앙 정렬
            Bounds b = GetBounds(rends);
            if (b.size.y > 0.0001f) inst.transform.localScale = Vector3.one * (StatueHeight / b.size.y);
            b = GetBounds(rends);
            inst.transform.position += new Vector3(s.position.x - b.center.x, s.position.y - b.min.y, s.position.z - b.center.z);
            b = GetBounds(rends);

            // 머티리얼 이름이 맞으면 URP 머티리얼로 교체 (흰색/분홍색 방지)
            var mats = Mats.Create();
            foreach (var r in rends)
            {
                r.shadowCastingMode = ShadowCastingMode.Off; // Quest 성능
                var arr = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < arr.Length; i++)
                {
                    if (arr[i] == null) continue;
                    string n = arr[i].name;
                    Material rep = n.Contains("Concrete") ? mats.statue
                        : n.Contains("PaintRed") ? mats.paintRed
                        : n.Contains("PaintGreen") ? mats.paintGreen
                        : n.Contains("Rebar") ? mats.pipe
                        : null;
                    if (rep != null) { arr[i] = rep; changed = true; }
                }
                if (changed) r.sharedMaterials = arr;
            }

            // 충돌 판정(시선 판정용)을 모델 크기에 맞춤
            var box = s.GetComponent<BoxCollider>();
            if (box == null) box = s.gameObject.AddComponent<BoxCollider>();
            float w = Mathf.Max(b.size.x, b.size.z);
            box.center = s.InverseTransformPoint(b.center);
            box.size = new Vector3(w, b.size.y, w);

            var look = s.Find("LookTarget");
            if (look == null)
            {
                look = new GameObject("LookTarget").transform;
                look.SetParent(s, false);
            }
            look.position = new Vector3(s.position.x, b.min.y + b.size.y * 0.75f, s.position.z);
            ctrl.lookTarget = look;

            EditorUtility.SetDirty(box);
            EditorUtility.SetDirty(ctrl);
        }

        static Bounds GetBounds(Renderer[] rends)
        {
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }

        static SCP173Controller MakeStatue(Transform parent, Mats m)
        {
            var s = new GameObject("Statue_SCP173").transform;
            s.SetParent(parent, false);
            s.localPosition = Vector3.zero;
            s.rotation = Quaternion.LookRotation(Vector3.right, Vector3.up);

            var image = FindStatueImage();
            if (image != null)
            {
                var c = s.gameObject.AddComponent<SCP173Controller>();
                AttachStatueImage(c, image);
                return c;
            }

            var modelAsset = FindStatueModel();
            if (modelAsset != null)
            {
                var c = s.gameObject.AddComponent<SCP173Controller>();
                AttachStatueModel(c, modelAsset);
                return c;
            }

            Prim(PrimitiveType.Cube, "Base", s, new Vector3(0, 0.04f, 0), new Vector3(0.8f, 0.08f, 0.6f), m.statue);
            Prim(PrimitiveType.Capsule, "Body", s, new Vector3(0, 1.0f, 0), new Vector3(0.75f, 0.95f, 0.6f), m.statue);
            Prim(PrimitiveType.Cylinder, "Neck", s, new Vector3(0, 1.85f, 0), new Vector3(0.22f, 0.1f, 0.22f), m.statue);
            Prim(PrimitiveType.Sphere, "Head", s, new Vector3(0, 2.1f, 0.02f), new Vector3(0.5f, 0.55f, 0.5f), m.statue);
            var armL = Prim(PrimitiveType.Capsule, "Arm_L", s, new Vector3(-0.43f, 1.1f, 0), new Vector3(0.17f, 0.5f, 0.17f), m.statue);
            armL.transform.localRotation = Quaternion.Euler(0, 0, -8);
            var armR = Prim(PrimitiveType.Capsule, "Arm_R", s, new Vector3(0.43f, 1.1f, 0), new Vector3(0.17f, 0.5f, 0.17f), m.statue);
            armR.transform.localRotation = Quaternion.Euler(0, 0, 8);
            // 얼굴의 스프레이 페인트 자국
            Prim(PrimitiveType.Cube, "Paint_Eye_L", s, new Vector3(-0.1f, 2.15f, 0.25f), new Vector3(0.1f, 0.06f, 0.02f), m.paintRed);
            Prim(PrimitiveType.Cube, "Paint_Eye_R", s, new Vector3(0.1f, 2.15f, 0.25f), new Vector3(0.1f, 0.06f, 0.02f), m.paintGreen);
            Prim(PrimitiveType.Cube, "Paint_Mouth", s, new Vector3(0, 1.98f, 0.255f), new Vector3(0.22f, 0.03f, 0.02f), m.paintRed);
            var streak = Prim(PrimitiveType.Cube, "Paint_Streak", s, new Vector3(0.18f, 1.3f, 0.3f), new Vector3(0.05f, 0.45f, 0.02f), m.paintGreen);
            streak.transform.localRotation = Quaternion.Euler(0, 0, 20);

            var col = s.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 1.2f, 0);
            col.size = new Vector3(0.95f, 2.4f, 0.7f);

            var look = new GameObject("LookTarget").transform;
            look.SetParent(s, false);
            look.localPosition = new Vector3(0, 1.7f, 0);

            var ctrl = s.gameObject.AddComponent<SCP173Controller>();
            ctrl.lookTarget = look;
            return ctrl;
        }

        static GunController MakeGun(OVRCameraRig rig, Mats m)
        {
            var holster = new GameObject(HolsterName).transform;
            holster.SetParent(rig.transform, false);
            holster.localPosition = new Vector3(0f, 1.3f, 0.45f); // 시작 시 시야 바로 앞 (실행 중엔 시선을 따라옴)
            Cyl("HolsterRing", holster, new Vector3(0, -0.13f, 0), 0.14f, 0.01f, m.holster, Quaternion.identity, false);

            var gun = new GameObject("Gun").transform;
            gun.SetParent(holster, false);
            Box("Body", gun, new Vector3(0, 0, 0.02f), new Vector3(0.06f, 0.09f, 0.28f), m.gun, false);
            var grip = Box("Grip", gun, new Vector3(0, -0.085f, -0.07f), new Vector3(0.05f, 0.13f, 0.06f), m.gun, false);
            grip.transform.localRotation = Quaternion.Euler(15, 0, 0);
            Cyl("Barrel", gun, new Vector3(0, 0.01f, 0.2f), 0.02f, 0.14f, m.gunMetal, Quaternion.Euler(90, 0, 0), false);
            Box("Stripe_L", gun, new Vector3(0.031f, 0.015f, 0.02f), new Vector3(0.004f, 0.012f, 0.24f), m.gunAccent, false);
            Box("Stripe_R", gun, new Vector3(-0.031f, 0.015f, 0.02f), new Vector3(0.004f, 0.012f, 0.24f), m.gunAccent, false);
            Box("Sight", gun, new Vector3(0, 0.055f, 0.08f), new Vector3(0.015f, 0.02f, 0.04f), m.gunAccent, false);

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(gun, false);
            muzzle.localPosition = new Vector3(0, 0.01f, 0.28f);

            var col = gun.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, -0.02f, 0.05f);
            col.size = new Vector3(0.14f, 0.24f, 0.42f);

            var gc = gun.gameObject.AddComponent<GunController>();
            gc.holster = holster;
            gc.muzzle = muzzle;
            gc.laserMaterial = m.laser;
            gc.pointerMaterial = m.pointer;

            // 이전에 고른 외부 총 모델이 있으면 자동 적용
            string modelPath = EditorPrefs.GetString(GunModelPrefKey, "");
            if (!string.IsNullOrEmpty(modelPath))
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
                if (asset != null) AttachGunModel(gc, asset);
            }
            return gc;
        }

        static void MakeHintCanvas(Transform parent)
        {
            var canvas = MakeCanvas(parent, "HintCanvas", new Vector3(0, 1.5f, 1.5f), new Vector2(1000, 260), 0.0015f);
            var group = canvas.gameObject.AddComponent<CanvasGroup>();
            MakeImage(canvas.transform, "Background", Vector2.zero, new Vector2(1000, 260), new Color(0f, 0f, 0f, 0.6f));
            var text = MakeText(canvas.transform, "", Vector2.zero, new Vector2(960, 240), 38, Color.white, FontStyle.Normal);
            var hd = canvas.gameObject.AddComponent<HintDisplay>();
            hd.text = text;
            hd.group = group;
        }

        // =====================================================================
        // MainMenu / Success / Fail 씬
        // =====================================================================

        static void BuildMenuScene(Transform root, OVRCameraRig rig, Mats m, string kind)
        {
            Box("Floor", root, new Vector3(0, -0.1f, 0), new Vector3(30, 0.2f, 30), m.floor);
            for (int i = -2; i <= 2; i++)
                Box($"Pillar_{i}", root, new Vector3(i * 2.5f, 2f, 6f), new Vector3(0.4f, 4f, 0.4f), m.wall);
            Box("Backdrop", root, new Vector3(0, 2f, 6.4f), new Vector3(14f, 4f, 0.2f), m.innerFirewall);

            float canvasH = kind == SceneLoader.MainMenu ? 840f : 700f;
            var canvas = MakeCanvas(root, "MenuCanvas", new Vector3(0, 1.5f, 2.2f), new Vector2(1100, canvasH), 0.002f);
            MakeImage(canvas.transform, "Background", Vector2.zero, new Vector2(1100, canvasH), new Color(0.04f, 0.05f, 0.07f, 0.92f));

            string title, body;
            Color titleColor;
            MenuButton.ButtonAction first, second;
            string firstLabel, secondLabel;

            if (kind == SceneLoader.MainMenu)
            {
                title = "격리 구역 탈출";
                titleColor = new Color(1f, 0.75f, 0.2f);
                body = "격리 구역에 화재가 발생했습니다.\n" +
                       "불을 끄고, 방화벽을 열고, 탈출하세요.\n" +
                       "석상이 풀려나면 절대 눈을 떼지 마세요.\n\n" +
                       "왼손: 망치 (TRIGGER로 휘두르기)   오른손: 레이저 총 (TRIGGER로 발사)\n" +
                       "메뉴: 버튼을 가리키고 TRIGGER";
                first = MenuButton.ButtonAction.StartGame; firstLabel = "시작";
                second = MenuButton.ButtonAction.Quit; secondLabel = "종료";
            }
            else if (kind == SceneLoader.Success)
            {
                title = "탈출 성공";
                titleColor = new Color(0.3f, 1f, 0.5f);
                body = "시설에서 무사히 빠져나왔습니다.";
                first = MenuButton.ButtonAction.StartGame; firstLabel = "다시 하기";
                second = MenuButton.ButtonAction.MainMenu; secondLabel = "메인 메뉴";
            }
            else
            {
                title = "탈출 실패";
                titleColor = new Color(1f, 0.3f, 0.25f);
                body = "시설을 빠져나가지 못했습니다.";
                first = MenuButton.ButtonAction.StartGame; firstLabel = "다시 도전";
                second = MenuButton.ButtonAction.MainMenu; secondLabel = "메인 메뉴";
            }

            MakeText(canvas.transform, title, new Vector2(0, 250), new Vector2(1050, 120), 80, titleColor, FontStyle.Bold);
            MakeText(canvas.transform, body, new Vector2(0, 60), new Vector2(1040, 280), 30, Color.white, FontStyle.Normal);
            if (kind == SceneLoader.MainMenu)
            {
                MakeText(canvas.transform, "주의: 갑자기 놀라게 하는 장면(점프스케어)이 있습니다.\n부담되면 아래 '점프스케어 완화'를 켜세요.",
                    new Vector2(0, -110), new Vector2(1000, 80), 26, new Color(1f, 0.85f, 0.2f), FontStyle.Italic);
                MakeMenuButton(canvas.transform, firstLabel, new Vector2(-220, -230), first);
                MakeMenuButton(canvas.transform, secondLabel, new Vector2(220, -230), second);
                MakeMenuButton(canvas.transform, "점프스케어 완화: 꺼짐", new Vector2(0, -350), MenuButton.ButtonAction.ToggleReducedScare, 560f);
            }
            else
            {
                MakeMenuButton(canvas.transform, firstLabel, new Vector2(-220, -230), first);
                MakeMenuButton(canvas.transform, secondLabel, new Vector2(220, -230), second);
            }

            var ptr = rig.gameObject.AddComponent<VRRayPointer>();
            ptr.pointerMaterial = m.pointer;
        }

        static void MakeMenuButton(Transform parent, string label, Vector2 pos, MenuButton.ButtonAction action, float width = 380f)
        {
            var size = new Vector2(width, 100);
            var img = MakeImage(parent, "Button_" + label, pos, size, new Color(0.12f, 0.35f, 0.45f, 1f));
            var b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            var nav = b.navigation;
            nav.mode = Navigation.Mode.None;
            b.navigation = nav;
            var mb = img.gameObject.AddComponent<MenuButton>();
            mb.action = action;
            var bc = img.gameObject.AddComponent<BoxCollider>();
            bc.size = new Vector3(size.x, size.y, 20f);
            var txt = MakeText(img.transform, label, Vector2.zero, size, action == MenuButton.ButtonAction.ToggleReducedScare ? 38 : 44, Color.white, FontStyle.Bold);
            mb.label = txt;
        }

        // =====================================================================
        // UI 헬퍼
        // =====================================================================

        static Canvas MakeCanvas(Transform parent, string name, Vector3 pos, Vector2 size, float scale)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(parent, false);
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = size;
            rt.localPosition = pos;
            rt.localScale = Vector3.one * scale;
            return c;
        }

        static Image MakeImage(Transform parent, string name, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = color;
            return img;
        }

        static Text MakeText(Transform parent, string content, Vector2 pos, Vector2 size, int fontSize, Color color, FontStyle style)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var t = go.GetComponent<Text>();
            t.font = KoreanFont() ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.text = content;
            t.fontSize = fontSize;
            t.fontStyle = style;
            t.color = color;
            t.alignment = TextAnchor.MiddleCenter;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        // =====================================================================
        // 오브젝트 헬퍼
        // =====================================================================

        const string KoreanFontPath = RootFolder + "/Fonts/NotoSansKR-Bold.ttf";

        static Font KoreanFont()
        {
            var f = AssetDatabase.LoadAssetAtPath<Font>(KoreanFontPath);
            return f != null ? f : null;
        }

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        static Transform Point(Transform parent, string name, Vector3 pos)
        {
            var t = Child(parent, name);
            t.position = pos;
            return t;
        }

        static GameObject Box(string name, Transform parent, Vector3 pos, Vector3 size, Material mat, bool collider = true)
        {
            var g = Prim(PrimitiveType.Cube, name, parent, pos, size, mat);
            if (collider) g.AddComponent<BoxCollider>();
            return g;
        }

        static GameObject Cyl(string name, Transform parent, Vector3 pos, float radius, float height, Material mat, Quaternion rot, bool collider)
        {
            var g = Prim(PrimitiveType.Cylinder, name, parent, pos, new Vector3(radius * 2, height / 2, radius * 2), mat);
            g.transform.localRotation = rot;
            if (collider) g.AddComponent<BoxCollider>();
            return g;
        }

        /// <summary>프리미티브 생성 (기본 콜라이더는 제거)</summary>
        static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = name;
            var c = g.GetComponent<Collider>();
            if (c) Object.DestroyImmediate(c);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localScale = scale;
            g.GetComponent<Renderer>().sharedMaterial = mat;
            return g;
        }

        static void NoShadow(GameObject g)
        {
            var r = g.GetComponent<Renderer>();
            if (!r) return;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        static Light MakeLight(Transform parent, string name, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.5f, 0.15f);
            l.range = 11f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.enabled = false;
            return l;
        }

        // =====================================================================
        // 망치 + 장애물 + 레이저 이펙트
        // =====================================================================
        const string PropsFolder = RootFolder + "/Textures/Props";

        [MenuItem("VR Escape/10. Add Hammer + Obstacles + Laser FX (Game Scene)")]
        public static void HammerObstacleLaserMenu()
        {
            var root = GameObject.Find(GeneratedRoot);
            var gun = Object.FindFirstObjectByType<GunController>();
            if (root == null || gun == null)
            {
                Dialog("Game 씬을 열고 다시 실행하세요.");
                return;
            }
            var m = Mats.Create();
            MakeLaserFX(root.transform, gun, m);
            MakeHammer(root.transform, m);
            MakeObstacles(root.transform);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog("망치, 장애물 5개, 레이저 이펙트를 추가했습니다. Ctrl+S로 저장하세요.");
        }

        static readonly Vector3[] ObstaclePositions =
        {
            new Vector3(RailHalf, 0f, 0.5f),             // 출발 직후 (튜토리얼)
            new Vector3(-1.5f, 0f, RailHalf),            // 북쪽
            new Vector3(-RailHalf, 0f, -1.5f),           // 서쪽
            new Vector3(1.5f, 0f, -RailHalf),            // 남쪽
            new Vector3(ShellHalf + 1.2f, 0f, -DoorOffset), // 탈출구 바로 밖
        };

        static void MakeObstacles(Transform root)
        {
            foreach (var o in Object.FindObjectsByType<Obstacle>(FindObjectsSortMode.None))
                Object.DestroyImmediate(o.gameObject);
            var old = root.Find("Obstacles");
            if (old) Object.DestroyImmediate(old.gameObject);

            var parent = Child(root, "Obstacles");
            var crateMat = PropMat("Crate", new Color(0.55f, 0.38f, 0.2f));
            var barrelMat = PropMat("Barrel", new Color(0.5f, 0.32f, 0.17f));
            var smokeTex = LoadFxTexture("Smoke_2x2.png");
            var dustMat = FxMaterial("FX_Dust", smokeTex, new Color(0.55f, 0.48f, 0.38f, 1f), false);

            for (int i = 0; i < ObstaclePositions.Length; i++)
            {
                bool barrel = i % 2 == 1;
                var go = new GameObject(barrel ? $"Obstacle_Barrels_{i}" : $"Obstacle_Crates_{i}");
                go.transform.SetParent(parent, false);
                go.transform.position = ObstaclePositions[i];
                go.transform.rotation = Quaternion.Euler(0f, i * 37f, 0f);
                var visual = Child(go.transform, "Visual");

                if (barrel)
                {
                    Cyl("Barrel_A", visual, new Vector3(-0.34f, 0.47f, 0f), 0.32f, 0.94f, barrelMat, Quaternion.identity, false);
                    Cyl("Barrel_B", visual, new Vector3(0.34f, 0.47f, 0.08f), 0.32f, 0.94f, barrelMat, Quaternion.Euler(0f, 40f, 0f), false);
                }
                else
                {
                    Box("Crate_Big", visual, new Vector3(0f, 0.42f, 0f), new Vector3(0.84f, 0.84f, 0.84f), crateMat, false);
                    var small = Box("Crate_Small", visual, new Vector3(0.06f, 1.09f, 0.02f), new Vector3(0.5f, 0.5f, 0.5f), crateMat, false);
                    small.transform.localRotation = Quaternion.Euler(0f, 22f, 0f);
                }

                var col = go.AddComponent<BoxCollider>();
                col.center = new Vector3(0f, 0.55f, 0f);
                col.size = barrel ? new Vector3(1.35f, 1.0f, 0.75f) : new Vector3(0.9f, 1.1f, 0.9f);

                var dust = ChildSystem(go.transform, "Dust", new Vector3(0f, 0.5f, 0f));
                var dm = dust.main;
                dm.loop = false;
                dm.duration = 1f;
                dm.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.8f);
                dm.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
                dm.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
                dm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
                dm.startColor = new ParticleSystem.MinMaxGradient(Color.white);
                dm.gravityModifier = -0.05f;
                dm.maxParticles = 30;
                var de = dust.emission;
                de.rateOverTime = 0f;
                de.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)32) });
                var ds = dust.shape;
                ds.shapeType = ParticleSystemShapeType.Sphere;
                ds.radius = 0.45f;
                var dc = dust.colorOverLifetime;
                dc.enabled = true;
                dc.color = new ParticleSystem.MinMaxGradient(FadeGradient(Color.white, Color.white, 0.55f));
                var dsz = dust.sizeOverLifetime;
                dsz.enabled = true;
                dsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 2f));
                if (smokeTex != null)
                {
                    var tsa = dust.textureSheetAnimation;
                    tsa.enabled = true;
                    tsa.numTilesX = 2;
                    tsa.numTilesY = 2;
                    tsa.animation = ParticleSystemAnimationType.WholeSheet;
                    tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 1f);
                }
                SetupRenderer(dust.gameObject, dustMat, 2f);

                var ob = go.AddComponent<Obstacle>();
                ob.visual = visual.gameObject;
                ob.debrisMaterial = barrel ? barrelMat : crateMat;
                ob.dust = dust;
                ob.debrisArea = barrel ? new Vector3(1.3f, 0.95f, 0.7f) : new Vector3(0.85f, 1.2f, 0.85f);
            }
        }

        static Material PropMat(string name, Color fallback)
        {
            var m = Lit(name, fallback, null, 0.25f);
            var alb = LoadTexAt($"{PropsFolder}/{name}_Albedo.png", false);
            var nrm = LoadTexAt($"{PropsFolder}/{name}_Normal.png", true);
            if (alb != null)
            {
                m.SetTexture("_BaseMap", alb);
                m.SetColor("_BaseColor", Color.white);
            }
            if (nrm != null)
            {
                m.SetTexture("_BumpMap", nrm);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Texture2D LoadTexAt(string path, bool isNormal)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return null;
            var want = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != want || ti.wrapMode != TextureWrapMode.Repeat)
            {
                ti.textureType = want;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Hammer MakeHammer(Transform root, Mats m)
        {
            foreach (var h in Object.FindObjectsByType<Hammer>(FindObjectsSortMode.None))
            {
                if (h.holster != null && h.transform.IsChildOf(h.holster)) Object.DestroyImmediate(h.holster.gameObject);
                else Object.DestroyImmediate(h.gameObject);
            }
            var oldHolster = root.Find("HammerHolster");
            if (oldHolster) Object.DestroyImmediate(oldHolster.gameObject);
            var oldFx = root.Find("_HammerFX");
            if (oldFx) Object.DestroyImmediate(oldFx.gameObject);

            var glow = LoadFxTexture("Glow.png");
            if (glow == null) glow = LoadFxTexture("Ember.png");
            var handleMat = Lit("HammerHandle", new Color(0.45f, 0.28f, 0.14f), null, 0.3f);

            // 시작 시 시야 왼쪽 앞에 떠 있는 거치대 (실행 중 시선을 따라옴)
            var holster = Child(root, "HammerHolster");
            holster.position = new Vector3(RailHalf - 0.2f, 1.3f, -DoorOffset + 0.45f);
            Cyl("HolsterRing", holster, new Vector3(0f, -0.13f, 0f), 0.14f, 0.01f, m.holster, Quaternion.identity, false);

            var go = new GameObject("Hammer");
            go.transform.SetParent(holster, false);
            var pivot = Child(go.transform, "Pivot");
            Cyl("Handle", pivot, new Vector3(0f, 0.2f, 0f), 0.022f, 0.5f, handleMat, Quaternion.identity, false);
            Box("Head", pivot, new Vector3(0f, 0.45f, 0f), new Vector3(0.12f, 0.13f, 0.3f), m.gunMetal, false);
            Box("Face", pivot, new Vector3(0f, 0.45f, 0.165f), new Vector3(0.14f, 0.15f, 0.04f), m.gun, false);
            Box("Claw", pivot, new Vector3(0f, 0.46f, -0.18f), new Vector3(0.08f, 0.06f, 0.08f), m.gun, false);

            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.25f, 0f);
            col.size = new Vector3(0.22f, 0.62f, 0.38f);

            // 휘두를 때 머리에서 나오는 바람 궤적
            var trailMat = FxMaterial("FX_SwingTrail", glow, new Color(0.75f, 0.85f, 1f, 1f), true);
            var trail = new GameObject("SwingTrail").AddComponent<ParticleSystem>();
            trail.transform.SetParent(pivot, false);
            trail.transform.localPosition = new Vector3(0f, 0.45f, 0.1f);
            trail.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var tm = trail.main;
            tm.loop = false;
            tm.playOnAwake = false;
            tm.simulationSpace = ParticleSystemSimulationSpace.World;
            tm.startLifetime = 0.35f;
            tm.startSpeed = 0f;
            tm.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            tm.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            tm.maxParticles = 200;
            var te = trail.emission;
            te.rateOverTime = 0f;
            var ts = trail.shape;
            ts.shapeType = ParticleSystemShapeType.Sphere;
            ts.radius = 0.06f;
            var tc = trail.colorOverLifetime;
            tc.enabled = true;
            var tg = new Gradient();
            tg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0.5f, 0f), new GradientAlphaKey(0f, 1f) });
            tc.color = new ParticleSystem.MinMaxGradient(tg);
            SetupWaterRenderer(trail.gameObject, trailMat).maxParticleSize = 0.15f; // 화면의 15% 이상 커지지 않게

            // 맞았을 때 튀는 나무 조각
            var fx = Child(root, "_HammerFX");
            var chipMat = FxMaterial("FX_WoodChips", glow, new Color(0.75f, 0.55f, 0.3f, 1f), false);
            var chips = new GameObject("HitBurst").AddComponent<ParticleSystem>();
            chips.transform.SetParent(fx, false);
            chips.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var cm = chips.main;
            cm.loop = false;
            cm.playOnAwake = false;
            cm.simulationSpace = ParticleSystemSimulationSpace.World;
            cm.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            cm.startSpeed = new ParticleSystem.MinMaxCurve(3f, 7f);
            cm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
            cm.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            cm.gravityModifier = 1f;
            cm.maxParticles = 200;
            var ce = chips.emission;
            ce.rateOverTime = 0f;
            var cs = chips.shape;
            cs.shapeType = ParticleSystemShapeType.Sphere;
            cs.radius = 0.2f;
            var cr = SetupWaterRenderer(chips.gameObject, chipMat);
            cr.renderMode = ParticleSystemRenderMode.Stretch;
            cr.velocityScale = 0.03f;
            cr.lengthScale = 1f;

            var hammer = go.AddComponent<Hammer>();
            hammer.holster = holster;
            hammer.pivot = pivot;
            hammer.pointerMaterial = m.pointer;
            hammer.swingTrail = trail;
            hammer.hitBurst = chips;
            return hammer;
        }

        // =====================================================================
        // 외부 총 모델 (Asset Store) 적용
        // =====================================================================
        const string GunModelPrefKey = "VREscape_GunModelPath";
        static readonly string[] GunPrimitiveParts = { "Body", "Grip", "Barrel", "Stripe_L", "Stripe_R", "Sight" };
        const float GunModelLength = 0.32f;

        [MenuItem("VR Escape/18. Use Selected Model As Gun (select prefab in Project first)")]
        public static void UseSelectedGunModelMenu()
        {
            var sel = Selection.activeObject as GameObject;
            if (sel == null || !AssetDatabase.Contains(sel))
            {
                Dialog("Project 창에서 총 프리팹(또는 FBX)을 먼저 한 번 클릭해서 선택한 뒤 다시 실행하세요.");
                return;
            }
            var gun = Object.FindFirstObjectByType<GunController>();
            if (gun == null)
            {
                Dialog("Game 씬을 열고 다시 실행하세요.");
                return;
            }
            EditorPrefs.SetString(GunModelPrefKey, AssetDatabase.GetAssetPath(sel));
            AttachGunModel(gun, sel);
            Selection.activeGameObject = gun.gameObject;
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog("총 모델을 적용했습니다. Ctrl+S로 저장하세요.\n\nScene 뷰에서 확인해서 총구가 뒤쪽(손 쪽)을 향하면\n'18-1. Flip Gun Model 180'을 누르세요.\n(빨간 레이저는 Gun의 파란 화살표 방향으로 나갑니다)");
        }

        [MenuItem("VR Escape/18-1. Flip Gun Model 180")]
        public static void FlipGunModelMenu()
        {
            var gun = Object.FindFirstObjectByType<GunController>();
            var model = gun != null ? gun.transform.Find("Model") : null;
            if (model == null)
            {
                Dialog("적용된 총 모델이 없습니다. 먼저 18번을 실행하세요.");
                return;
            }
            model.Rotate(0f, 180f, 0f, Space.Self);
            FitGunModel(gun, model);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog("총 모델을 180° 돌렸습니다. Ctrl+S로 저장하세요.");
        }

        static void AttachGunModel(GunController gun, GameObject asset)
        {
            var g = gun.transform;
            var old = g.Find("Model");
            if (old) Object.DestroyImmediate(old.gameObject);
            foreach (var n in GunPrimitiveParts)
            {
                var part = g.Find(n);
                if (part) part.gameObject.SetActive(false);
            }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, g);
            if (PrefabUtility.IsPartOfPrefabInstance(inst))
                PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            inst.name = "Model";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (var rb in inst.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            // 가장 긴 축을 총의 앞뒤(Z)로 맞춤
            var lb = LocalBounds(g, inst);
            if (lb.size.x >= lb.size.y && lb.size.x >= lb.size.z) inst.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            else if (lb.size.y >= lb.size.x && lb.size.y >= lb.size.z) inst.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            FitGunModel(gun, inst.transform);
        }

        /// <summary>길이 맞춤 + 손 위치로 정렬 + 총구/판정 위치 갱신</summary>
        static void FitGunModel(GunController gun, Transform model)
        {
            var g = gun.transform;
            var lb = LocalBounds(g, model.gameObject);
            if (lb.size.z > 0.0001f) model.localScale *= GunModelLength / lb.size.z;
            lb = LocalBounds(g, model.gameObject);
            model.localPosition += new Vector3(-lb.center.x, -0.01f - lb.center.y, 0.03f - lb.center.z);
            lb = LocalBounds(g, model.gameObject);

            if (gun.muzzle != null)
            {
                gun.muzzle.localPosition = new Vector3(lb.center.x, lb.center.y + lb.extents.y * 0.2f, lb.max.z + 0.01f);
                gun.muzzle.localRotation = Quaternion.identity;
                EditorUtility.SetDirty(gun.muzzle);
            }
            var col = g.GetComponent<BoxCollider>();
            if (col != null)
            {
                col.center = lb.center;
                col.size = Vector3.Max(lb.size + new Vector3(0.05f, 0.05f, 0.05f), new Vector3(0.12f, 0.16f, 0.35f));
                EditorUtility.SetDirty(col);
            }
            EditorUtility.SetDirty(model);
            EditorUtility.SetDirty(gun);
        }

        /// <summary>model의 모든 렌더러를 parent 기준 좌표로 감싸는 상자</summary>
        static Bounds LocalBounds(Transform parent, GameObject model)
        {
            var rends = model.GetComponentsInChildren<Renderer>(true);
            bool init = false;
            var b = new Bounds(Vector3.zero, Vector3.zero);
            foreach (var r in rends)
            {
                var wb = r.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var lp = parent.InverseTransformPoint(corner);
                    if (!init) { b = new Bounds(lp, Vector3.zero); init = true; }
                    else b.Encapsulate(lp);
                }
            }
            return b;
        }

        // =====================================================================
        // 사운드 (효과음 + 배경음악)
        // =====================================================================
        const string AudioFolder = RootFolder + "/Audio";
        const string BgmPath = AudioFolder + "/BGM/BackroomBGM.mp3";

        [MenuItem("VR Escape/19. Second Pipe + Water 25s + Darker + Soft-Statue Fix (Game Scene)")]
        public static void SecondPipeMenu()
        {
            var root = GameObject.Find(GeneratedRoot);
            var flow = Object.FindFirstObjectByType<GameFlowManager>();
            var water = Object.FindFirstObjectByType<WaterRiser>();
            if (root == null || flow == null)
            {
                Dialog("Game 씬을 열고 다시 실행하세요.");
                return;
            }
            var m = Mats.Create();

            // 1) 남동쪽 구석에 배수관 추가 (이미 있으면 다시 만듦)
            var old2 = root.transform.Find("Pipe2");
            if (old2) Object.DestroyImmediate(old2.gameObject);
            if (water != null)
            {
                water.rippleSources = null;
                water.rippleCenters = null;
                water.followers = null;
            }
            var pipe2 = MakePipeAt(root.transform, "Pipe2", 1f, -1f, m);
            pipe2.spray = MakeWaterJet(pipe2.transform.parent, pipe2, water);
            // 기존 배수관 물줄기도 목록에 다시 등록
            foreach (var p in Object.FindObjectsByType<BreakablePipe>(FindObjectsSortMode.None))
            {
                if (p == pipe2 || p.spray == null || water == null) continue;
                var splash = p.spray.transform.Find("Splash");
                water.rippleSources = Append(water.rippleSources, p.spray);
                if (splash != null)
                {
                    water.rippleCenters = Append(water.rippleCenters, splash);
                    water.followers = Append(water.followers, splash);
                }
            }

            // 2) 물 게임오버 +5초
            if (water != null) { water.finalRiseTime = 25f; EditorUtility.SetDirty(water); }

            // 3) 더 어둡게 + 강조 (배수관 2개 마커 포함)
            SetupLighting(true);
            SetupAtmosphere(root.transform, flow);

            // 4) 점프스케어 완화 이미지가 검게 보이는 문제
            var ctrl = Object.FindFirstObjectByType<SCP173Controller>();
            var img = FindStatueImage();
            if (ctrl != null && img != null) AttachStatueImage(ctrl, img);

            // 5) 새 배수관 소리 포함 사운드 다시 연결
            AddSounds(root.transform);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog("적용했습니다. Ctrl+S로 저장하세요.\n\n- 남동쪽 구석에 배수관 추가 (둘 중 하나만 맞혀도 됨)\n- 물 게임오버 20초 → 25초\n- 기본 조명 더 어둡게\n- 완화 모드 캐릭터가 검게 보이는 문제 수정\n- 사운드 다시 연결 완료");
        }

        [MenuItem("VR Escape/17. Very Dark + Highlights + Bigger Targets + Reduced-Scare (Game Scene)")]
        public static void DarkHighlightMenu()
        {
            var root = GameObject.Find(GeneratedRoot);
            var flow = Object.FindFirstObjectByType<GameFlowManager>();
            if (root == null || flow == null)
            {
                Dialog("Game 씬을 열고 다시 실행하세요.");
                return;
            }

            // 1) 아주 어둡게 + 강조 (조명/경광등/목표·장애물 표시/거치대 조명 다시 생성)
            SetupLighting(true);
            SetupAtmosphere(root.transform, flow);

            // 2) 밸브 1.5배 (판정도 크게)
            var pipe = Object.FindFirstObjectByType<BreakablePipe>();
            if (pipe != null)
            {
                pipe.transform.localScale = new Vector3(ValveRadius * 2f, ValveHeight / 2f, ValveRadius * 2f);
                var vc = pipe.GetComponent<BoxCollider>();
                if (vc) { vc.size = ValveColliderSize; EditorUtility.SetDirty(vc); }
                var vert = pipe.transform.parent != null ? pipe.transform.parent.Find("Pipe_Vertical") : null;
                if (vert) vert.localScale = new Vector3(0.44f, vert.localScale.y, 0.44f);
                EditorUtility.SetDirty(pipe.transform);
            }

            // 3) 버튼 1.3배
            foreach (var b in Object.FindObjectsByType<TargetButton>(FindObjectsSortMode.None))
            {
                b.transform.localScale = new Vector3(ButtonRadius * 2f, ButtonHeight / 2f, ButtonRadius * 2f);
                var plate = b.transform.parent != null ? b.transform.parent.Find("Backplate") : null;
                if (plate) plate.localScale = ButtonPlateScale;
                EditorUtility.SetDirty(b.transform);
            }

            // 4) 점프스케어 완화용 이미지
            var ctrl = Object.FindFirstObjectByType<SCP173Controller>();
            var img = FindStatueImage();
            if (ctrl != null && img != null) AttachStatueImage(ctrl, img);

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog("적용했습니다. Ctrl+S로 저장하세요.\n\n다음으로 MainMenu 씬을 열고 '2. Rebuild Current Scene' → '14. Add Sounds' → Ctrl+S 하면\n메인 화면에 '점프스케어 완화' 버튼이 생깁니다.");
        }

        [MenuItem("VR Escape/16. Boost Light Intensity (Game Scene)")]
        public static void BoostLightsMenu()
        {
            var flow = Object.FindFirstObjectByType<GameFlowManager>();
            if (flow == null)
            {
                Dialog("Game 씬을 열고 다시 실행하세요.");
                return;
            }
            // URP는 거리 제곱으로 빛이 약해지므로 세기를 크게 올림 (주변광은 그대로 어둡게)
            if (flow.roomLights != null)
                foreach (var l in flow.roomLights) if (l) { l.intensity = 1.1f; l.range = 12f; EditorUtility.SetDirty(l); }
            if (flow.emergencyLights != null)
                foreach (var l in flow.emergencyLights) if (l) { l.intensity = 3f; l.range = 12f; EditorUtility.SetDirty(l); }
            if (flow.siren != null)
            {
                flow.siren.lightIntensity = 60f;
                if (flow.siren.lights != null)
                    foreach (var l in flow.siren.lights) if (l) { l.range = 20f; EditorUtility.SetDirty(l); }
                EditorUtility.SetDirty(flow.siren);
            }
            var fc = Object.FindFirstObjectByType<FireController>();
            if (fc != null)
            {
                fc.lightIntensity = 25f;
                if (fc.fireLights != null)
                    foreach (var l in fc.fireLights) if (l) { l.range = 11f; EditorUtility.SetDirty(l); }
                EditorUtility.SetDirty(fc);
            }
            foreach (var mk in Object.FindObjectsByType<ObjectiveMarker>(FindObjectsSortMode.None))
            {
                mk.lightIntensity = 8f;
                EditorUtility.SetDirty(mk);
            }
            if (flow.siren != null)
            {
                // 경광등을 천장 바로 밑으로 (닫힌 내벽에 가려지지 않게)
                flow.siren.transform.position = new Vector3(flow.siren.transform.position.x, WallH - 0.12f, flow.siren.transform.position.z);
                EditorUtility.SetDirty(flow.siren.transform);
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog("조명 세기를 올렸습니다. Ctrl+S로 저장하세요.\n\n시작 조명 0.7→12, 비상등 →10, 경광등 6→60, 불빛 3.2→25, 목표 조명 2.5→8");
        }

        [MenuItem("VR Escape/15. Siren Beacon + Hammer Grip Angle (Game Scene)")]
        public static void SirenHammerMenu()
        {
            var root = GameObject.Find(GeneratedRoot);
            var flow = Object.FindFirstObjectByType<GameFlowManager>();
            if (root == null || flow == null)
            {
                Dialog("Game 씬을 열고 다시 실행하세요.");
                return;
            }
            SetupAtmosphere(root.transform, flow); // 경광등 포함 (조명/목표 표시도 다시 생성)

            var hammer = Object.FindFirstObjectByType<Hammer>();
            if (hammer != null)
            {
                hammer.heldLocalEuler = new Vector3(35f, 0f, 0f);
                hammer.swingAngle = 100f;
                EditorUtility.SetDirty(hammer);
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog("적용했습니다. Ctrl+S로 저장하세요.\n\n- 물이 차오를 때 사이렌 + 붉은 회전 경광등\n- 망치를 앞으로 기울여 쥠\n- 안내 문구는 스크립트에 반영되어 있어 따로 할 일 없음");
        }

        [MenuItem("VR Escape/14. Add Sounds + BGM (Current Scene) - run this LAST")]
        public static void AddSoundsMenu()
        {
            var root = GameObject.Find(GeneratedRoot);
            if (root == null)
            {
                Dialog("현재 씬에 _VREscape_Generated가 없습니다.");
                return;
            }
            int n = AddSounds(root.transform);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog($"사운드 {n}개와 배경음악을 연결했습니다. Ctrl+S로 저장하세요.\n\n다른 VR Escape 메뉴(6, 10~13번 등)를 실행하면 일부 소리가 빠질 수 있으니, 그 뒤에 이 메뉴를 한 번 더 실행하세요.");
        }

        static int AddSounds(Transform root)
        {
            if (!AssetDatabase.IsValidFolder(AudioFolder)) return 0;
            int count = 0;

            // ---- 배경음악 (모든 씬) ----
            var bgmClip = LoadBgm();
            if (bgmClip != null)
            {
                var oldBgm = root.Find("BGM");
                if (oldBgm) Object.DestroyImmediate(oldBgm.gameObject);
                var bgm = new GameObject("BGM").AddComponent<AudioSource>();
                bgm.transform.SetParent(root, false);
                bgm.clip = bgmClip;
                bgm.loop = true;
                bgm.playOnAwake = true;
                bgm.volume = 0.35f;
                bgm.spatialBlend = 0f;
                bgm.priority = 0;
                count++;
            }

            // ---- 메뉴 씬: 버튼 클릭 ----
            foreach (var ptr in Object.FindObjectsByType<VRRayPointer>(FindObjectsSortMode.None))
            {
                ptr.clickSound = Sfx(ptr.transform, "SFX_Click", "UI_Click", false, 0.7f, false);
                EditorUtility.SetDirty(ptr); count++;
            }

            // ---- Game 씬 ----
            var flow = Object.FindFirstObjectByType<GameFlowManager>();
            if (flow != null)
            {
                flow.alarmSound = Sfx(flow.transform, "SFX_Alarm", "Alarm_Loop", true, 0.18f, false);
                flow.powerDownSound = Sfx(flow.transform, "SFX_PowerDown", "Power_Down", false, 0.7f, false);
                EditorUtility.SetDirty(flow); count += 2;
            }

            var gun = Object.FindFirstObjectByType<GunController>();
            if (gun != null)
            {
                gun.shotSound = Sfx(gun.transform, "SFX_Shot", "Laser_Shot", false, 0.6f, false);
                gun.grabSound = Sfx(gun.transform, "SFX_Grab", "Grab", false, 0.8f, false);
                if (gun.impactSparks != null)
                    gun.impactSound = Sfx(gun.impactSparks.transform, "SFX_Impact", "Laser_Impact", false, 0.8f, true, 1f, 18f);
                EditorUtility.SetDirty(gun); count += 3;
            }

            var hammer = Object.FindFirstObjectByType<Hammer>();
            if (hammer != null)
            {
                hammer.swingSound = Sfx(hammer.transform, "SFX_Swing", "Hammer_Swing", false, 0.7f, false);
                hammer.hitSound = Sfx(hammer.transform, "SFX_Hit", "Hammer_Hit", false, 1f, false);
                hammer.grabSound = Sfx(hammer.transform, "SFX_Grab", "Grab", false, 0.8f, false);
                EditorUtility.SetDirty(hammer); count += 3;
            }

            foreach (var o in Object.FindObjectsByType<Obstacle>(FindObjectsSortMode.None))
            {
                o.breakSound = Sfx(o.transform, "SFX_Break", "Wood_Break", false, 0.9f, true, 1f, 18f);
                EditorUtility.SetDirty(o); count++;
            }

            foreach (var f in Object.FindObjectsByType<Firewall>(FindObjectsSortMode.None))
            {
                f.moveSound = Sfx(f.transform, "SFX_Move", "Firewall_Move", false, 0.4f, true, 1f, 14f);
                EditorUtility.SetDirty(f); count++;
            }

            foreach (var b in Object.FindObjectsByType<TargetButton>(FindObjectsSortMode.None))
            {
                b.hitSound = Sfx(b.transform, "SFX_Hit", "Button_Hit", false, 0.8f, true, 1f, 22f);
                EditorUtility.SetDirty(b); count++;
            }

            foreach (var pipe in Object.FindObjectsByType<BreakablePipe>(FindObjectsSortMode.None))
            {
                pipe.burstSound = Sfx(pipe.transform, "SFX_Burst", "Pipe_Burst", false, 1f, true, 1f, 25f);
                pipe.sprayLoop = Sfx(pipe.spray != null ? pipe.spray.transform : pipe.transform, "SFX_Spray", "Water_Spray_Loop", true, 0.6f, true, 1f, 16f);
                EditorUtility.SetDirty(pipe); count += 2;
            }

            var fc = Object.FindFirstObjectByType<FireController>();
            if (fc != null && fc.fires != null)
            {
                var loops = new List<AudioSource>();
                foreach (var f in fc.fires)
                    if (f != null) loops.Add(Sfx(f.transform, "SFX_FireLoop", "Fire_Loop", true, 0.5f, true, 1f, 9f));
                fc.fireLoops = loops.ToArray();
                EditorUtility.SetDirty(fc); count += loops.Count;
            }

            var scp = Object.FindFirstObjectByType<SCP173Controller>();
            if (scp != null)
            {
                scp.scrapeSound = Sfx(scp.transform, "SFX_Scrape", "Statue_Scrape_Loop", true, 0.9f, true, 1f, 15f);
                EditorUtility.SetDirty(scp); count++;
            }
            return count;
        }

        /// <summary>parent 아래에 이름이 같은 효과음 오브젝트를 (다시) 만든다</summary>
        static AudioSource Sfx(Transform parent, string name, string clipName, bool loop, float volume, bool spatial,
            float minDist = 1f, float maxDist = 15f)
        {
            var old = parent.Find(name);
            if (old) Object.DestroyImmediate(old.gameObject);
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{AudioFolder}/SFX/{clipName}.wav");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = loop;
            src.playOnAwake = false;
            src.volume = volume;
            src.spatialBlend = spatial ? 1f : 0f;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = minDist;
            src.maxDistance = maxDist;
            src.dopplerLevel = 0f;
            return src;
        }

        static AudioClip LoadBgm()
        {
            var ai = AssetImporter.GetAtPath(BgmPath) as AudioImporter;
            if (ai == null) return null;
            var st = ai.defaultSampleSettings;
            if (st.loadType != AudioClipLoadType.Streaming)
            {
                // 5분짜리 곡: 메모리에 통째로 풀지 않고 스트리밍 (Quest 메모리 절약)
                st.loadType = AudioClipLoadType.Streaming;
                st.compressionFormat = AudioCompressionFormat.Vorbis;
                st.quality = 0.6f;
                ai.defaultSampleSettings = st;
                ai.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(BgmPath);
        }

        [MenuItem("VR Escape/13. Darker + Water 2-3 + Fast Hammer + Gray-Screen Fix (Game Scene)")]
        public static void Update2215Menu()
        {
            var root = GameObject.Find(GeneratedRoot);
            var flow = Object.FindFirstObjectByType<GameFlowManager>();
            var gun = Object.FindFirstObjectByType<GunController>();
            if (root == null || flow == null)
            {
                Dialog("Game 씬을 열고 다시 실행하세요.");
                return;
            }
            var m = Mats.Create();

            SetupLighting(true);                 // 더 어둡게
            SetupAtmosphere(root.transform, flow);
            MakeHammer(root.transform, m);       // 빠른 스윙 + 궤적 크기 제한
            if (gun != null) MakeLaserFX(root.transform, gun, m);

            var water = Object.FindFirstObjectByType<WaterRiser>();
            if (water != null) { water.fastRiseFraction = 0.6f; EditorUtility.SetDirty(water); }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog("적용했습니다. Ctrl+S로 저장하세요.\n\n- 조명 더 어둡게\n- 처음 물 차오름 90% → 60%\n- 망치 스윙 0.3초 → 0.2초\n- 얼굴 가까이에서 시야가 회색으로 덮이는 현상 수정");
        }

        [MenuItem("VR Escape/12. Apply 22h Update - Water, Fire, Hammer, Korean (Game Scene)")]
        public static void Update22Menu()
        {
            var root = GameObject.Find(GeneratedRoot);
            if (root == null || Object.FindFirstObjectByType<GameFlowManager>() == null)
            {
                Dialog("Game 씬을 열고 다시 실행하세요.");
                return;
            }
            var m = Mats.Create();

            // 망치 (더 세게, 파티클 크게, 각도 70°) + 장애물 (먼지 크게)
            MakeHammer(root.transform, m);
            MakeObstacles(root.transform);

            // 불: 9곳, 더 크게
            var fc = Object.FindFirstObjectByType<FireController>();
            if (fc != null)
            {
                if (fc.fires != null)
                    foreach (var f in fc.fires) if (f != null) Object.DestroyImmediate(f.gameObject);
                var list = new List<ParticleSystem>();
                foreach (var p in FirePositions) list.Add(MakeFire(fc.transform, p));
                fc.fires = list.ToArray();
                fc.lightIntensity = 3.2f;
                EditorUtility.SetDirty(fc);
            }

            // SCP-173 속도 2/3
            var scp = Object.FindFirstObjectByType<SCP173Controller>();
            if (scp != null) { scp.moveSpeed = 1.33f; EditorUtility.SetDirty(scp); }

            // 한국어 폰트
            var font = KoreanFont();
            if (font != null)
            {
                foreach (var t in Object.FindObjectsByType<Text>(FindObjectsSortMode.None))
                {
                    t.font = font;
                    if (t.GetComponentInParent<HintDisplay>() != null) { t.fontSize = 38; t.fontStyle = FontStyle.Normal; }
                    EditorUtility.SetDirty(t);
                }
            }

            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog("적용했습니다. Ctrl+S로 저장하세요.\n\n메뉴 화면을 한국어로 바꾸려면 MainMenu / Success / Fail 씬을 각각 열고\n'2. Rebuild Current Scene' → Ctrl+S 하세요." +
                   (font == null ? "\n\n⚠ 한국어 폰트가 없습니다: " + KoreanFontPath : ""));
        }

        [MenuItem("VR Escape/11. Apply Dotted Laser + Hammer Pickup + SCP Speed (Game Scene)")]
        public static void LaserHammerPickupMenu()
        {
            var root = GameObject.Find(GeneratedRoot);
            var gun = Object.FindFirstObjectByType<GunController>();
            if (root == null || gun == null)
            {
                Dialog("Game 씬을 열고 다시 실행하세요.");
                return;
            }
            var m = Mats.Create();
            MakeLaserFX(root.transform, gun, m);
            MakeHammer(root.transform, m);

            var scp = Object.FindFirstObjectByType<SCP173Controller>();
            if (scp != null)
            {
                scp.moveSpeed = 2f;
                EditorUtility.SetDirty(scp);
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog("적용했습니다. Ctrl+S로 저장하세요.\n\n- 레이저: 평소 점선, 발사 시 굵은 실선 + 진동\n- 망치: 왼쪽 앞에서 왼손으로 집기, 시야 안의 장애물만 부서짐\n- SCP-173 속도 3 → 2");
        }

        static void MakeLaserFX(Transform root, GunController gun, Mats m)
        {
            var old = root.Find("_LaserFX");
            if (old) Object.DestroyImmediate(old.gameObject);
            var fx = Child(root, "_LaserFX");

            var glow = LoadFxTexture("Glow.png");
            if (glow == null) glow = LoadFxTexture("Ember.png");
            var sparkMat = FxMaterial("FX_LaserSpark", glow, new Color(1f, 0.6f, 0.35f, 1f), true);
            var glowMat = FxMaterial("FX_LaserGlow", glow, new Color(1f, 0.25f, 0.15f, 1f), true);
            var beamMat = FxMaterial("FX_LaserBeam", null, new Color(2.5f, 0.75f, 0.5f, 1f), true); // 발사 빔: 밝은 실선
            beamMat.SetTexture("_BaseMap", null);
            var dashTex = LoadTexAt($"{FxFolder}/LaserDash.png", false);
            var dottedMat = FxMaterial("FX_LaserDotted", dashTex, new Color(1f, 0.2f, 0.15f, 1f), true); // 조준선: 점선
            gun.laserMaterial = dottedMat;

            // 맞은 지점: 불꽃 파편
            var sparks = new GameObject("ImpactSparks").AddComponent<ParticleSystem>();
            sparks.transform.SetParent(fx, false);
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var sm = sparks.main;
            sm.loop = false;
            sm.playOnAwake = false;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
            sm.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            sm.gravityModifier = 0.8f;
            sm.maxParticles = 200;
            var se = sparks.emission;
            se.rateOverTime = 0f;
            var ss = sparks.shape;
            ss.shapeType = ParticleSystemShapeType.Cone;
            ss.angle = 55f;
            ss.radius = 0.02f;
            var sc = sparks.colorOverLifetime;
            sc.enabled = true;
            sc.color = new ParticleSystem.MinMaxGradient(FadeGradient(Color.white, new Color(1f, 0.35f, 0.1f), 1f));
            var sr = SetupWaterRenderer(sparks.gameObject, sparkMat);
            sr.renderMode = ParticleSystemRenderMode.Stretch;
            sr.velocityScale = 0.03f;
            sr.lengthScale = 1f;

            // 맞은 지점: 빛 번쩍임
            var glowPs = new GameObject("ImpactGlow").AddComponent<ParticleSystem>();
            glowPs.transform.SetParent(fx, false);
            glowPs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var gm = glowPs.main;
            gm.loop = false;
            gm.playOnAwake = false;
            gm.simulationSpace = ParticleSystemSimulationSpace.World;
            gm.startLifetime = 0.15f;
            gm.startSpeed = 0f;
            gm.startSize = 0.45f;
            gm.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            gm.maxParticles = 10;
            var ge = glowPs.emission;
            ge.rateOverTime = 0f;
            var gs = glowPs.shape;
            gs.shapeType = ParticleSystemShapeType.Sphere;
            gs.radius = 0.001f;
            var gc = glowPs.colorOverLifetime;
            gc.enabled = true;
            var gg = new Gradient();
            gg.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            gc.color = new ParticleSystem.MinMaxGradient(gg);
            SetupWaterRenderer(glowPs.gameObject, glowMat).maxParticleSize = 0.2f;

            // 총구 섬광 + 발광 링
            if (gun.muzzle != null)
            {
                var oldFlash = gun.muzzle.Find("MuzzleFlash");
                if (oldFlash) Object.DestroyImmediate(oldFlash.gameObject);
                var oldEmit = gun.muzzle.Find("Emitter");
                if (oldEmit) Object.DestroyImmediate(oldEmit.gameObject);

                var flash = new GameObject("MuzzleFlash").AddComponent<ParticleSystem>();
                flash.transform.SetParent(gun.muzzle, false);
                flash.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var fm = flash.main;
                fm.loop = false;
                fm.playOnAwake = false;
                fm.simulationSpace = ParticleSystemSimulationSpace.Local;
                fm.startLifetime = 0.07f;
                fm.startSpeed = 0f;
                fm.startSize = 0.14f;
                fm.startColor = new ParticleSystem.MinMaxGradient(Color.white);
                fm.maxParticles = 5;
                var fe = flash.emission;
                fe.rateOverTime = 0f;
                var fs = flash.shape;
                fs.shapeType = ParticleSystemShapeType.Sphere;
                fs.radius = 0.001f;
                SetupWaterRenderer(flash.gameObject, glowMat).maxParticleSize = 0.1f;
                gun.muzzleFlash = flash;

                var emitMat = Lit("LaserEmitter", new Color(1f, 0.2f, 0.12f), new Color(1f, 0.2f, 0.1f) * 2f);
                Cyl("Emitter", gun.muzzle, new Vector3(0f, 0f, -0.012f), 0.024f, 0.02f, emitMat, Quaternion.Euler(90f, 0f, 0f), false);
            }

            gun.beamMaterial = beamMat;
            gun.impactSparks = sparks;
            gun.impactGlow = glowPs;
            EditorUtility.SetDirty(gun);
        }

        // =====================================================================
        // 어두운 조명 + 목표 강조 (마커, 안내 화살표)
        // =====================================================================

        [MenuItem("VR Escape/8. Dark Lighting + Objective Highlights In Current Scene")]
        public static void AtmosphereMenu()
        {
            var root = GameObject.Find(GeneratedRoot);
            var flow = Object.FindFirstObjectByType<GameFlowManager>();
            if (root == null || flow == null)
            {
                Dialog("Game 씬을 열고 다시 실행하세요.");
                return;
            }
            SetupLighting(true);
            SetupAtmosphere(root.transform, flow);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog("어두운 조명과 목표 강조를 적용했습니다. Ctrl+S로 저장하세요.");
        }

        static void SetupAtmosphere(Transform root, GameFlowManager flow)
        {
            var old = root.Find("_Atmosphere");
            if (old) Object.DestroyImmediate(old.gameObject);
            var atm = Child(root, "_Atmosphere");

            // 시작 조명(화재 때 꺼짐) / 비상등(탈출 때 켜짐)
            var lampMat = Lit("CeilingLamp", new Color(0.9f, 0.92f, 0.95f), new Color(0.6f, 0.65f, 0.7f));
            var room = new List<Light>();
            foreach (var p in new[] { new Vector3(-3.5f, 3.6f, 0f), new Vector3(3.5f, 3.6f, 0f) })
            {
                room.Add(PointLight(atm, "RoomLight", p, new Color(0.9f, 0.95f, 1f), 12f, 1.1f)); // 아주 희미하게
                Box("CeilingLamp", atm, new Vector3(p.x, WallH - 0.03f, p.z), new Vector3(1.4f, 0.05f, 0.4f), lampMat, false);
            }
            var emergency = new List<Light>
            {
                PointLight(atm, "EmergencyLight", new Vector3(0f, 3.6f, 0f), new Color(1f, 0.28f, 0.22f), 12f, 3f),
                PointLight(atm, "EmergencyLight", new Vector3(RoomHalf + 1.5f, 3.2f, -DoorOffset), new Color(1f, 0.28f, 0.22f), 10f, 2.5f),
            };
            foreach (var l in emergency) l.enabled = false;
            flow.roomLights = room.ToArray();
            flow.emergencyLights = emergency.ToArray();

            // 천장 회전 경광등 (물이 차오를 때 켜짐)
            var sirenRoot = Child(atm, "SirenBeacon");
            sirenRoot.position = new Vector3(0f, WallH - 0.12f, 0f); // 천장 바로 밑: 닫힌 내벽(3m)에 가려지지 않게
            var sirenBaseMat = Lit("SirenBase", new Color(0.15f, 0.15f, 0.17f), null, 0.5f, 0.6f);
            var sirenDomeMat = Lit("SirenDome", new Color(0.8f, 0.08f, 0.05f), new Color(0.1f, 0.01f, 0f), 0.9f);
            Cyl("Mount", sirenRoot, new Vector3(0f, 0.18f, 0f), 0.04f, 0.3f, sirenBaseMat, Quaternion.identity, false);
            Cyl("Base", sirenRoot, new Vector3(0f, 0.02f, 0f), 0.2f, 0.06f, sirenBaseMat, Quaternion.identity, false);
            var dome = Prim(PrimitiveType.Sphere, "Dome", sirenRoot, new Vector3(0f, -0.08f, 0f), new Vector3(0.3f, 0.26f, 0.3f), sirenDomeMat);
            NoShadow(dome);
            var rotor = Child(sirenRoot, "Rotor");
            var spotGo = new GameObject("RotatingSpot");
            spotGo.transform.SetParent(rotor, false);
            spotGo.transform.localPosition = new Vector3(0f, -0.08f, 0f);
            spotGo.transform.localRotation = Quaternion.Euler(22f, 0f, 0f); // 수평에서 살짝 아래로
            var spot = spotGo.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.spotAngle = 70f;
            spot.range = 20f;
            spot.color = new Color(1f, 0.12f, 0.06f);
            spot.intensity = 60f;
            spot.shadows = LightShadows.None;
            spot.enabled = false;
            var siren = sirenRoot.gameObject.AddComponent<SirenBeacon>();
            siren.rotor = rotor;
            siren.lights = new[] { spot };
            siren.beaconRenderer = dome.GetComponent<Renderer>();
            flow.siren = siren;

            // 목표 마커
            var glowTex = LoadFxTexture("Glow.png");
            if (glowTex == null) glowTex = LoadFxTexture("Ember.png");
            var orange = new Color(1f, 0.45f, 0.1f);
            var green = new Color(0.2f, 1f, 0.4f);

            int pi = 0;
            foreach (var pipe in Object.FindObjectsByType<BreakablePipe>(FindObjectsSortMode.None))
            {
                Vector3 inward = -pipe.transform.position;
                inward.y = 0f;
                MakeMarker(atm, "Pipe" + (pi++), ObjectiveMarker.Kind.Pipe, pipe.transform.position, inward.normalized, 0.35f, orange, glowTex, pipe, null);
            }

            int i = 0;
            foreach (var b in Object.FindObjectsByType<TargetButton>(FindObjectsSortMode.None))
                MakeMarker(atm, "Button" + (i++), ObjectiveMarker.Kind.Button, b.transform.position, b.transform.up, 0.15f, green, glowTex, null, b);

            // 레일을 막는 장애물 강조 (막고 있을 때만 켜짐)
            var yellow = new Color(1f, 0.8f, 0.2f);
            int oi = 0;
            foreach (var o in Object.FindObjectsByType<Obstacle>(FindObjectsSortMode.None))
                MakeMarker(atm, "Obstacle" + (oi++), ObjectiveMarker.Kind.Obstacle, o.transform.position + Vector3.up * 0.7f, Vector3.up, 0.5f, yellow, glowTex, null, null, o);

            // 집기 전 총/망치를 비추는 작은 조명 (집으면 거치대와 함께 꺼짐)
            var gunForLight = Object.FindFirstObjectByType<GunController>();
            if (gunForLight != null && gunForLight.holster != null) HolsterLight(gunForLight.holster);
            var hammerForLight = Object.FindFirstObjectByType<Hammer>();
            if (hammerForLight != null && hammerForLight.holster != null) HolsterLight(hammerForLight.holster);

            // 플레이어 안내 화살표
            foreach (var g in Object.FindObjectsByType<ObjectiveGuide>(FindObjectsSortMode.None))
                Object.DestroyImmediate(g.gameObject);
            MakeGuide(atm);

            EditorUtility.SetDirty(flow);
        }

        static void HolsterLight(Transform holster)
        {
            var old = holster.Find("HolsterLight");
            if (old) Object.DestroyImmediate(old.gameObject);
            var go = new GameObject("HolsterLight");
            go.transform.SetParent(holster, false);
            go.transform.localPosition = new Vector3(0f, 0.25f, -0.1f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.75f, 0.9f, 1f);
            l.range = 1.2f;
            l.intensity = 1.5f;
            l.shadows = LightShadows.None;
        }

        static Light PointLight(Transform parent, string name, Vector3 pos, Color c, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = c;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            return l;
        }

        static void MakeMarker(Transform parent, string name, ObjectiveMarker.Kind kind, Vector3 target, Vector3 normal, float offset,
            Color c, Texture2D glowTex, BreakablePipe pipe, TargetButton btn, Obstacle obstacle = null)
        {
            var go = new GameObject("Marker_" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = target + normal * offset;
            go.transform.rotation = Quaternion.identity;

            var mk = go.AddComponent<ObjectiveMarker>();
            mk.kind = kind;
            mk.pipe = pipe;
            mk.button = btn;
            mk.obstacle = obstacle;
            mk.color = c;

            string cname = kind == ObjectiveMarker.Kind.Pipe ? "Orange" : kind == ObjectiveMarker.Kind.Button ? "Green" : "Yellow";

            // 후광 (항상 플레이어를 향하는 빛 번짐)
            var haloMat = FxMaterial("FX_Glow_" + cname, glowTex, c, true);
            var halo = Prim(PrimitiveType.Quad, "Halo", go.transform, Vector3.zero, Vector3.one * 1.5f, haloMat);
            halo.AddComponent<Billboard>();
            NoShadow(halo);

            // 위에서 가리키는 화살표
            var arrowMat = Unlit("Marker_" + cname, c);
            var arrow = new GameObject("Arrow").transform;
            arrow.SetParent(go.transform, false);
            arrow.localPosition = Vector3.up * 0.95f;
            var head = new GameObject("Head");
            head.transform.SetParent(arrow, false);
            head.transform.localRotation = Quaternion.Euler(180f, 0f, 0f); // 꼭짓점이 아래
            head.AddComponent<MeshFilter>().sharedMesh = ConeMesh(0.14f, 0.28f, 16);
            head.AddComponent<MeshRenderer>().sharedMaterial = arrowMat;
            Cyl("Shaft", arrow, new Vector3(0f, 0.18f, 0f), 0.04f, 0.36f, arrowMat, Quaternion.identity, false);

            // 색 조명
            var l = PointLight(go.transform, "GlowLight", go.transform.position + normal * 0.5f, c, 3.5f, 0f);
            l.enabled = false;

            mk.halo = halo.transform;
            mk.arrow = arrow;
            mk.glowLight = l;
        }

        static void MakeGuide(Transform parent)
        {
            var go = new GameObject("ObjectiveGuide");
            go.transform.SetParent(parent, false);
            var visual = new GameObject("Visual").transform;
            visual.SetParent(go.transform, false);
            var mat = Unlit("GuideArrow", Color.white);

            var head = new GameObject("Head");
            head.transform.SetParent(visual, false);
            head.transform.localPosition = new Vector3(0f, 0f, 0.04f);
            head.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // 꼭짓점이 +Z(목표 방향)
            head.AddComponent<MeshFilter>().sharedMesh = ConeMesh(0.05f, 0.11f, 16);
            head.AddComponent<MeshRenderer>().sharedMaterial = mat;
            Cyl("Shaft", visual, new Vector3(0f, 0f, -0.04f), 0.015f, 0.1f, mat, Quaternion.Euler(90f, 0f, 0f), false);

            var guide = go.AddComponent<ObjectiveGuide>();
            guide.visual = visual.gameObject;
        }

        static Mesh ConeMesh(float radius, float height, int seg)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i < seg; i++)
            {
                float a0 = 2f * Mathf.PI * i / seg, a1 = 2f * Mathf.PI * (i + 1) / seg;
                var p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                var p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                int b = v.Count;
                v.Add(p0); v.Add(new Vector3(0f, height, 0f)); v.Add(p1);   // 옆면
                t.Add(b); t.Add(b + 1); t.Add(b + 2);
                b = v.Count;
                v.Add(p0); v.Add(p1); v.Add(Vector3.zero);                  // 밑면
                t.Add(b); t.Add(b + 1); t.Add(b + 2);
            }
            var m = new Mesh { name = "Cone" };
            m.vertices = v.ToArray();
            m.triangles = t.ToArray();
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        // =====================================================================
        // 맵 텍스처 (크기에 맞춰 반복되도록 UV 재계산)
        // =====================================================================
        const string MapTexFolder = RootFolder + "/Textures/MapTextures";

        // (머티리얼 이름, 텍스처 이름, 반복 크기 m — 0이면 면마다 한 장)
        static readonly string[] MapMat = { "Floor", "Wall", "Ceiling", "OuterFirewall", "InnerFirewall", "HazardMark", "Rail", "Pipe", "Water" };
        static readonly string[] MapTex = { "Floor_Concrete", "Wall_Concrete", "Ceiling_MetalPanel", "Firewall_OrangeSteel", "Firewall_BrushedSteel", "Hazard_Stripes", "Hazard_Stripes", "Pipe_RustyMetal", "Water" };
        static readonly float[] MapTile = { 4f, 4f, 4f, 0f, 0f, 1.5f, 1f, 0f, 3f };

        [MenuItem("VR Escape/7. Apply Map Textures In Current Scene")]
        public static void ApplyMapTexturesMenu()
        {
            var root = GameObject.Find(GeneratedRoot);
            if (root == null)
            {
                Dialog("현재 씬에 _VREscape_Generated가 없습니다.");
                return;
            }
            if (!ApplyMapTextures(root.transform))
            {
                Dialog($"텍스처를 찾지 못했습니다.\n{MapTexFolder} 폴더에 텍스처를 넣어주세요.");
                return;
            }
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog("맵 텍스처를 적용했습니다. Ctrl+S로 저장하세요.");
        }

        static bool ApplyMapTextures(Transform root)
        {
            if (!AssetDatabase.IsValidFolder(MapTexFolder)) return false;
            var tileOf = new Dictionary<Material, float>();

            for (int i = 0; i < MapMat.Length; i++)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/{MapMat[i]}.mat");
                if (mat == null) continue;
                bool isWater = MapMat[i] == "Water";
                var alb = isWater ? null : LoadMapTex($"{MapTex[i]}_Albedo.png", false);
                var nrm = LoadMapTex(isWater ? "Water_Normal.png" : $"{MapTex[i]}_Normal.png", true);

                if (alb != null)
                {
                    mat.SetTexture("_BaseMap", alb);
                    mat.SetColor("_BaseColor", Color.white);
                    if (MapMat[i] == "Rail" || MapMat[i] == "HazardMark")
                    {
                        mat.DisableKeyword("_EMISSION");
                        mat.SetColor("_EmissionColor", Color.black);
                    }
                }
                if (nrm != null)
                {
                    mat.SetTexture("_BumpMap", nrm);
                    mat.SetFloat("_BumpScale", 1f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                EditorUtility.SetDirty(mat);
                tileOf[mat] = MapTile[i];
            }
            if (tileOf.Count == 0) return false;

            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (r.sharedMaterial == null) continue;
                if (!tileOf.TryGetValue(r.sharedMaterial, out float tile) || tile <= 0f) continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.vertexCount != 24) continue; // 큐브만
                mf.sharedMesh = BoxUVMesh(r.transform.lossyScale, tile);
            }
            AssetDatabase.SaveAssets();
            return true;
        }

        static Texture2D LoadMapTex(string fileName, bool isNormal)
        {
            string path = $"{MapTexFolder}/{fileName}";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return null;
            var wantType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != wantType || ti.wrapMode != TextureWrapMode.Repeat || ti.maxTextureSize > 1024)
            {
                ti.textureType = wantType;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.maxTextureSize = 1024;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Mesh baseCube;

        static Mesh BoxUVMesh(Vector3 scale, float tile)
        {
            if (baseCube == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
                baseCube = tmp.GetComponent<MeshFilter>().sharedMesh;
                Object.DestroyImmediate(tmp);
            }
            var v = baseCube.vertices;
            var n = baseCube.normals;
            var uv = new Vector2[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = Vector3.Scale(v[i], scale);
                float ax = Mathf.Abs(n[i].x), ay = Mathf.Abs(n[i].y), az = Mathf.Abs(n[i].z);
                if (ax >= ay && ax >= az) uv[i] = new Vector2(p.z, p.y) / tile;
                else if (ay >= az) uv[i] = new Vector2(p.x, p.z) / tile;
                else uv[i] = new Vector2(p.x, p.y) / tile;
            }
            var m = new Mesh { name = "BoxUV" };
            m.vertices = v;
            m.normals = n;
            m.triangles = baseCube.triangles;
            m.uv = uv;
            m.RecalculateTangents();
            m.RecalculateBounds();
            return m;
        }

        // =====================================================================
        // 불 (플립북 불꽃 + 연기 + 불씨)
        // =====================================================================
        const string FxFolder = RootFolder + "/Textures/FX";

        [MenuItem("VR Escape/6. Upgrade Fire In Current Scene")]
        public static void UpgradeFireMenu()
        {
            var fc = Object.FindFirstObjectByType<FireController>();
            if (fc == null)
            {
                Dialog("현재 씬에 FireController가 없습니다. Game 씬을 열고 다시 실행하세요.");
                return;
            }
            var positions = new List<Vector3>();
            if (fc.fires != null)
            {
                foreach (var f in fc.fires)
                {
                    if (f == null) continue;
                    var p = f.transform.position;
                    positions.Add(new Vector3(p.x, 0f, p.z));
                    Object.DestroyImmediate(f.gameObject);
                }
            }
            var list = new List<ParticleSystem>();
            foreach (var p in positions) list.Add(MakeFire(fc.transform, p));
            fc.fires = list.ToArray();
            EditorUtility.SetDirty(fc);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog($"불 {list.Count}개를 새 이펙트로 교체했습니다. Ctrl+S로 저장하세요.\n(Scene 뷰에서 보려면 Play를 눌러 화재 단계까지 진행하세요)");
        }

        static readonly Vector3[] FirePositions =
        {
            new Vector3(-6.8f, 0, -1.5f), new Vector3(1.5f, 0, 6.8f), new Vector3(6.8f, 0, 2.0f),
            new Vector3(-2.0f, 0, -6.8f), new Vector3(3.2f, 0, -0.8f),
            new Vector3(-3.6f, 0, 3.4f), new Vector3(3.8f, 0, 3.8f), new Vector3(3.6f, 0, -6.9f), new Vector3(-3.2f, 0, -3.6f),
        };

        static Texture2D LoadFxTexture(string fileName)
        {
            string path = $"{FxFolder}/{fileName}";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) return null;
            if (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp)
            {
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.npotScale = TextureImporterNPOTScale.None;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material FxMaterial(string name, Texture2D tex, Color color, bool additive)
        {
            var m = Particle(name, color, additive);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            EditorUtility.SetDirty(m);
            return m;
        }

        static ParticleSystem MakeFire(Transform parent, Vector3 floorPos)
        {
            EnsureFolder(MatFolder);
            var flameTex = LoadFxTexture("Fire_Flipbook_8x8.png");
            var smokeTex = LoadFxTexture("Smoke_2x2.png");
            var emberTex = LoadFxTexture("Ember.png");
            var flameMat = FxMaterial("FX_Flame", flameTex, Color.white, true);
            var smokeMat = FxMaterial("FX_Smoke", smokeTex, new Color(0.16f, 0.15f, 0.14f, 1f), false);
            var emberMat = FxMaterial("FX_Ember", emberTex, new Color(1f, 0.6f, 0.2f, 1f), true);

            // ---- 불꽃 (루트) ----
            var go = new GameObject("Fire");
            go.transform.SetParent(parent, false);
            go.transform.position = floorPos + Vector3.up * 0.7f;
            go.transform.rotation = Quaternion.Euler(-90, 0, 0); // 로컬 +Z = 위쪽
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 2.3f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f);
            main.startColor = new ParticleSystem.MinMaxGradient(Color.white, new Color(1f, 0.85f, 0.75f, 1f));
            main.maxParticles = 30;

            var em = ps.emission;
            em.rateOverTime = 16f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 5f;
            sh.radius = 0.4f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(FadeGradient(Color.white, Color.white, 1f));

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            var szCurve = new AnimationCurve(new Keyframe(0f, 0.7f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.75f));
            sz.size = new ParticleSystem.MinMaxCurve(1f, szCurve);

            if (flameTex != null)
            {
                var tsa = ps.textureSheetAnimation;
                tsa.enabled = true;
                tsa.numTilesX = 8;
                tsa.numTilesY = 8;
                tsa.animation = ParticleSystemAnimationType.WholeSheet;
                tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 0.6f));
                tsa.cycleCount = 1;
            }
            SetupRenderer(go, flameMat, 4f);

            // ---- 연기 ----
            var smoke = ChildSystem(go.transform, "Smoke", new Vector3(0, 0, 1.0f));
            var sm = smoke.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(2.4f, 3.2f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 0.75f);
            sm.startSize = new ParticleSystem.MinMaxCurve(1.0f, 1.6f);
            sm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            sm.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            sm.maxParticles = 20;
            var sem = smoke.emission;
            sem.rateOverTime = 5f;
            var ssh = smoke.shape;
            ssh.shapeType = ParticleSystemShapeType.Cone;
            ssh.angle = 10f;
            ssh.radius = 0.3f;
            var scol = smoke.colorOverLifetime;
            scol.enabled = true;
            scol.color = new ParticleSystem.MinMaxGradient(FadeGradient(Color.white, Color.white, 0.45f));
            var ssz = smoke.sizeOverLifetime;
            ssz.enabled = true;
            ssz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 2.5f));
            var srot = smoke.rotationOverLifetime;
            srot.enabled = true;
            srot.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            if (smokeTex != null)
            {
                var stsa = smoke.textureSheetAnimation;
                stsa.enabled = true;
                stsa.numTilesX = 2;
                stsa.numTilesY = 2;
                stsa.animation = ParticleSystemAnimationType.WholeSheet;
                stsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 1f); // 입자마다 무작위 모양
            }
            SetupRenderer(smoke.gameObject, smokeMat, 3f);

            // ---- 불씨 ----
            var embers = ChildSystem(go.transform, "Embers", Vector3.zero);
            var emn = embers.main;
            emn.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
            emn.startSpeed = new ParticleSystem.MinMaxCurve(1.0f, 2.2f);
            emn.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            emn.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.75f, 0.3f, 1f), new Color(1f, 0.45f, 0.1f, 1f));
            emn.gravityModifier = -0.15f;
            emn.maxParticles = 30;
            var eem = embers.emission;
            eem.rateOverTime = 14f;
            var esh = embers.shape;
            esh.shapeType = ParticleSystemShapeType.Cone;
            esh.angle = 20f;
            esh.radius = 0.25f;
            var ecol = embers.colorOverLifetime;
            ecol.enabled = true;
            ecol.color = new ParticleSystem.MinMaxGradient(FadeGradient(Color.white, new Color(1f, 0.3f, 0.05f), 1f));
            var nz = embers.noise;
            nz.enabled = true;
            nz.strength = 0.6f;
            nz.frequency = 1.2f;
            nz.scrollSpeed = 0.5f;
            nz.quality = ParticleSystemNoiseQuality.Low;
            SetupRenderer(embers.gameObject, emberMat, 1f);

            return ps;
        }

        static ParticleSystem ChildSystem(Transform parent, string name, Vector3 localPos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            return ps;
        }

        static void SetupRenderer(GameObject go, Material mat, float maxSize)
        {
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = mat;
            r.maxParticleSize = maxSize; // VR에서 가까이 가도 잘리지 않게
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }

        /// <summary>처음엔 투명 → 빠르게 나타남 → 서서히 사라짐</summary>
        static Gradient FadeGradient(Color start, Color end, float peakAlpha)
        {
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(start, 0f), new GradientColorKey(end, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peakAlpha, 0.12f), new GradientAlphaKey(peakAlpha * 0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        static WaterRiser MakeWater(Transform parent, Material mat)
        {
            var go = new GameObject("Water");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0, 0.02f, 0);
            go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var riser = go.AddComponent<WaterRiser>();
            riser.size = RoomHalf * 2 - WallT;
            riser.waterRenderer = mr;
            return riser;
        }

        /// <summary>
        /// 터진 배수관 물줄기: 굵은 물줄기 + 물안개 + 물방울 + 수면에 떨어지는 곳의 물보라
        /// </summary>
        static ParticleSystem MakeWaterJet(Transform parent, BreakablePipe pipe, WaterRiser water)
        {
            Vector3 toCenter = -pipe.transform.position;
            toCenter.y = 0f;
            Vector3 outDir = toCenter.sqrMagnitude > 0.001f ? toCenter.normalized : new Vector3(1f, 0f, -1f).normalized; // 방 안쪽
            Vector3 dir = (outDir + Vector3.down * 0.21f).normalized;                                                  // 살짝 아래로
            Vector3 origin = pipe.transform.position + outDir * 0.32f;
            const float speed = 5.5f;

            var glow = LoadFxTexture("Glow.png");
            if (glow == null) glow = LoadFxTexture("Ember.png");
            var waterMat = FxMaterial("FX_WaterJet", glow, new Color(0.72f, 0.82f, 0.92f, 1f), false);
            var mistMat = FxMaterial("FX_WaterMist", glow, new Color(0.8f, 0.86f, 0.92f, 1f), false);

            // ---- 굵은 물줄기 (늘어난 빌보드) ----
            var go = new GameObject("WaterJet");
            go.transform.SetParent(parent, false);
            go.transform.position = origin;
            go.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            var jet = go.AddComponent<ParticleSystem>();
            jet.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var jm = jet.main;
            jm.loop = true;
            jm.playOnAwake = false;
            jm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 0.8f);
            jm.startSpeed = new ParticleSystem.MinMaxCurve(speed - 0.4f, speed + 0.4f);
            jm.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.11f);
            jm.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            jm.gravityModifier = 1f;
            jm.maxParticles = 220;
            var je = jet.emission;
            je.rateOverTime = 160f;
            var js = jet.shape;
            js.shapeType = ParticleSystemShapeType.Cone;
            js.angle = 3f;
            js.radius = 0.03f;
            var jc = jet.colorOverLifetime;
            jc.enabled = true;
            jc.color = new ParticleSystem.MinMaxGradient(FadeGradient(Color.white, Color.white, 0.75f));
            var jr = SetupWaterRenderer(go, waterMat);
            jr.renderMode = ParticleSystemRenderMode.Stretch;
            jr.velocityScale = 0.06f;
            jr.lengthScale = 2f;

            // ---- 물안개 ----
            var mist = ChildSystem(go.transform, "Mist", Vector3.zero);
            var mm = mist.main;
            mm.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
            mm.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.5f);
            mm.startSize = new ParticleSystem.MinMaxCurve(0.2f, 0.45f);
            mm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            mm.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            mm.gravityModifier = 0.2f;
            mm.maxParticles = 50;
            var me = mist.emission;
            me.rateOverTime = 28f;
            var ms = mist.shape;
            ms.shapeType = ParticleSystemShapeType.Cone;
            ms.angle = 22f;
            ms.radius = 0.05f;
            var mc = mist.colorOverLifetime;
            mc.enabled = true;
            mc.color = new ParticleSystem.MinMaxGradient(FadeGradient(Color.white, Color.white, 0.2f));
            var msz = mist.sizeOverLifetime;
            msz.enabled = true;
            msz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 2.2f));
            SetupWaterRenderer(mist.gameObject, mistMat);

            // ---- 흩어지는 물방울 ----
            var drops = ChildSystem(go.transform, "Droplets", Vector3.zero);
            var dm = drops.main;
            dm.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.0f);
            dm.startSpeed = new ParticleSystem.MinMaxCurve(3f, 6.5f);
            dm.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
            dm.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            dm.gravityModifier = 1.2f;
            dm.maxParticles = 100;
            var de = drops.emission;
            de.rateOverTime = 70f;
            var ds = drops.shape;
            ds.shapeType = ParticleSystemShapeType.Cone;
            ds.angle = 14f;
            ds.radius = 0.04f;
            var dr = SetupWaterRenderer(drops.gameObject, waterMat);
            dr.renderMode = ParticleSystemRenderMode.Stretch;
            dr.velocityScale = 0.03f;
            dr.lengthScale = 1.5f;

            // ---- 수면에 떨어지는 곳의 물보라 (수면 높이를 따라 올라감) ----
            Vector3 v = dir * speed;
            float g = 9.81f;
            float t = (v.y + Mathf.Sqrt(v.y * v.y + 2f * g * origin.y)) / g;
            Vector3 impact = new Vector3(origin.x + v.x * t, 0.02f, origin.z + v.z * t);

            var splash = ChildSystem(go.transform, "Splash", Vector3.zero);
            splash.transform.position = impact;
            splash.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); // 위로
            var sm = splash.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 2.8f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            sm.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            sm.gravityModifier = 1f;
            sm.maxParticles = 80;
            var se = splash.emission;
            se.rateOverTime = 70f;
            var ss = splash.shape;
            ss.shapeType = ParticleSystemShapeType.Cone;
            ss.angle = 35f;
            ss.radius = 0.25f;
            var sr = SetupWaterRenderer(splash.gameObject, waterMat);
            sr.renderMode = ParticleSystemRenderMode.Stretch;
            sr.velocityScale = 0.04f;
            sr.lengthScale = 1.5f;

            var foam = ChildSystem(splash.transform, "Foam", Vector3.zero);
            var fm = foam.main;
            fm.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            fm.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            fm.startSize = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            fm.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            fm.startColor = new ParticleSystem.MinMaxGradient(Color.white);
            fm.maxParticles = 30;
            var fe = foam.emission;
            fe.rateOverTime = 20f;
            var fs = foam.shape;
            fs.shapeType = ParticleSystemShapeType.Cone;
            fs.angle = 60f;
            fs.radius = 0.3f;
            var fc = foam.colorOverLifetime;
            fc.enabled = true;
            fc.color = new ParticleSystem.MinMaxGradient(FadeGradient(Color.white, Color.white, 0.3f));
            var fsz = foam.sizeOverLifetime;
            fsz.enabled = true;
            fsz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 1.8f));
            SetupWaterRenderer(foam.gameObject, mistMat);

            if (water != null)
            {
                water.rippleSources = Append(water.rippleSources, jet);
                water.rippleCenters = Append(water.rippleCenters, splash.transform);
                water.followers = Append(water.followers, splash.transform);
                EditorUtility.SetDirty(water);
            }
            return jet;
        }

        static T[] Append<T>(T[] arr, T item) where T : Object
        {
            var list = new List<T>();
            if (arr != null) foreach (var a in arr) if (a != null) list.Add(a);
            list.Add(item);
            return list.ToArray();
        }

        static ParticleSystemRenderer SetupWaterRenderer(GameObject go, Material mat)
        {
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = mat;
            r.maxParticleSize = 2f;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        // =====================================================================
        // 21시 업데이트를 기존 Game 씬에 적용
        // =====================================================================

        [MenuItem("VR Escape/9. Apply Gun-Start + Darker Light + Water Update (Game Scene)")]
        public static void ApplyLatestUpdateMenu()
        {
            var root = GameObject.Find(GeneratedRoot);
            var flow = Object.FindFirstObjectByType<GameFlowManager>();
            if (root == null || flow == null)
            {
                Dialog("Game 씬을 열고 다시 실행하세요.");
                return;
            }

            // 1) 조명 + 목표 강조 다시 만들기 (어두운 값)
            SetupLighting(true);
            SetupAtmosphere(root.transform, flow);

            // 2) 석상 이미지 다시 적용 (발광)
            var ctrl = Object.FindFirstObjectByType<SCP173Controller>();
            var img = FindStatueImage();
            if (ctrl != null && img != null) AttachStatueImage(ctrl, img);

            // 3) 물: 박스 → 철렁이는 격자 수면
            var oldWater = Object.FindFirstObjectByType<WaterRiser>();
            var waterMat = AssetDatabase.LoadAssetAtPath<Material>($"{MatFolder}/Water.mat");
            WaterRiser riser = null;
            if (oldWater != null)
            {
                var parent = oldWater.transform.parent;
                Object.DestroyImmediate(oldWater.gameObject);
                riser = MakeWater(parent != null ? parent : root.transform, waterMat);
                flow.water = riser;
            }

            // 4) 배수관 물줄기 교체
            var pipe = Object.FindFirstObjectByType<BreakablePipe>();
            if (pipe != null)
            {
                if (pipe.spray != null) Object.DestroyImmediate(pipe.spray.gameObject);
                var pipeParent = pipe.transform.parent != null ? pipe.transform.parent : root.transform;
                pipe.spray = MakeWaterJet(pipeParent, pipe, riser);
                EditorUtility.SetDirty(pipe);
            }

            // 5) 총 거치대를 시야 앞 위치로 (실행 중에는 시선을 따라옴)
            var gun = Object.FindFirstObjectByType<GunController>();
            if (gun != null && gun.holster != null)
            {
                gun.holster.localPosition = new Vector3(0f, 1.3f, 0.45f);
                gun.holster.localRotation = Quaternion.identity;
                EditorUtility.SetDirty(gun.holster);
            }

            EditorUtility.SetDirty(flow);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            Dialog("적용했습니다. Ctrl+S로 저장하세요.\n\n- 총을 집어야 레일이 움직입니다\n- 조명이 더 어두워지고 석상은 은은하게 빛납니다\n- 물줄기와 수면이 바뀌었습니다");
        }

        // =====================================================================
        // 머티리얼 (Assets/VREscape/Materials 에 저장)
        // =====================================================================

        class Mats
        {
            public Material floor, wall, ceiling, outerFirewall, innerFirewall, hazard, lightPanel, exitSign, rail;
            public Material plate, buttonIdle, buttonArmed, buttonPressed;
            public Material pipe, valve, valveBroken, water;
            public Material statue, paintRed, paintGreen;
            public Material gun, gunMetal, gunAccent, holster, laser, pointer;
            public Material fireParticle, sprayParticle;

            public static Mats Create()
            {
                EnsureFolder(RootFolder);
                EnsureFolder(MatFolder);
                var m = new Mats
                {
                    floor = Lit("Floor", new Color(0.22f, 0.23f, 0.25f), null, 0.2f),
                    wall = Lit("Wall", new Color(0.55f, 0.56f, 0.58f), null, 0.15f),
                    ceiling = Lit("Ceiling", new Color(0.3f, 0.31f, 0.33f)),
                    outerFirewall = Lit("OuterFirewall", new Color(0.85f, 0.45f, 0.1f), null, 0.4f, 0.5f),
                    innerFirewall = Lit("InnerFirewall", new Color(0.45f, 0.47f, 0.52f), null, 0.5f, 0.7f),
                    hazard = Lit("HazardMark", new Color(0.9f, 0.75f, 0.1f), null, 0.2f),
                    lightPanel = Lit("LightPanel", Color.white, new Color(1f, 0.95f, 0.85f) * 1.2f),
                    exitSign = Lit("ExitSign", new Color(0.1f, 0.6f, 0.2f), new Color(0.1f, 1f, 0.3f) * 1.5f),
                    rail = Lit("Rail", new Color(0.9f, 0.75f, 0.1f), new Color(0.5f, 0.4f, 0.05f)),
                    plate = Lit("ButtonPlate", new Color(0.12f, 0.12f, 0.14f), null, 0.4f, 0.6f),
                    buttonIdle = Lit("Button_Idle", new Color(0.05f, 0.25f, 0.1f), new Color(0.02f, 0.15f, 0.05f)),
                    buttonArmed = Lit("Button_Armed", new Color(0.2f, 1f, 0.4f), new Color(0.15f, 1f, 0.35f) * 2.5f),
                    buttonPressed = Lit("Button_Pressed", new Color(0.35f, 0.05f, 0.05f), new Color(0.3f, 0.02f, 0.02f)),
                    pipe = Lit("Pipe", new Color(0.4f, 0.45f, 0.5f), null, 0.6f, 0.8f),
                    valve = Lit("Valve", new Color(0.85f, 0.1f, 0.08f), new Color(0.5f, 0.03f, 0.02f), 0.5f, 0.3f),
                    valveBroken = Lit("Valve_Broken", new Color(0.2f, 0.08f, 0.06f), null, 0.3f, 0.5f),
                    water = TransparentLit("Water", new Color(0.12f, 0.4f, 0.6f, 0.55f)),
                    statue = Lit("Statue", new Color(0.72f, 0.67f, 0.58f), null, 0.1f),
                    paintRed = Lit("Paint_Red", new Color(0.6f, 0.08f, 0.05f), null, 0.4f),
                    paintGreen = Lit("Paint_Green", new Color(0.15f, 0.45f, 0.1f), null, 0.4f),
                    gun = Lit("Gun", new Color(0.12f, 0.13f, 0.15f), null, 0.5f, 0.6f),
                    gunMetal = Lit("GunMetal", new Color(0.5f, 0.52f, 0.55f), null, 0.8f, 1f),
                    gunAccent = Lit("GunAccent", new Color(0.1f, 0.9f, 1f), new Color(0.1f, 0.9f, 1f) * 1.5f),
                    holster = Lit("Holster", new Color(0.1f, 0.9f, 1f), new Color(0.1f, 0.8f, 1f)),
                    laser = Unlit("Laser", new Color(1f, 0.15f, 0.1f)),
                    pointer = Unlit("Pointer", new Color(0.3f, 0.85f, 1f)),
                    fireParticle = Particle("FireParticle", Color.white, true),
                    sprayParticle = Particle("WaterSprayParticle", new Color(0.85f, 0.93f, 1f, 0.8f), false),
                };
                AssetDatabase.SaveAssets();
                return m;
            }
        }

        static Material GetOrCreate(string name, Shader shader)
        {
            string path = $"{MatFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            return mat;
        }

        static Shader FindShader(string urpName)
        {
            var s = Shader.Find(urpName);
            if (s == null) s = Shader.Find("Standard");
            return s;
        }

        static Material Lit(string name, Color color, Color? emission = null, float smoothness = 0.3f, float metallic = 0f)
        {
            var m = GetOrCreate(name, FindShader("Universal Render Pipeline/Lit"));
            // 이미 텍스처가 입혀진 재질은 색/발광을 덮어쓰지 않음 (텍스처가 가려지는 버그 방지)
            bool textured = m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null;
            m.SetColor("_BaseColor", textured ? Color.white : color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            if (emission.HasValue && !textured)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.black);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material TransparentLit(string name, Color color)
        {
            var m = Lit(name, color, null, 0.9f);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Unlit(string name, Color color)
        {
            var m = GetOrCreate(name, FindShader("Universal Render Pipeline/Unlit"));
            m.SetColor("_BaseColor", color);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Particle(string name, Color color, bool additive)
        {
            var m = GetOrCreate(name, FindShader("Universal Render Pipeline/Particles/Unlit"));
            m.SetColor("_BaseColor", color);
            Texture2D tex = null;
            try { tex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"); }
            catch { /* 없으면 사각 파티클로 표시됨 */ }
            if (tex) m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            string name = Path.GetFileName(path);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }

        static void Dialog(string msg) => EditorUtility.DisplayDialog("VR Escape", msg, "확인");
    }
}
