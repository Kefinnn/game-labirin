// Unity 2022.3 LTS. Letakkan di folder Editor, bukan di folder Scripts runtime.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace LabirinLompat.EditorTools
{
    public static class LabirinProjectBuilder
    {
        const string Root = "Assets/LabirinLompat";
        const string Generated = Root + "/Generated";
        const int SolidLayer = 8;
        const int PlayerLayer = 9;
        static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();

        [Serializable] public class P { public float x, y, z; public Vector3 V => new Vector3(x,y,z); }
        [Serializable] public class Segment { public P position; public float rotationY; }
        [Serializable] public class Layout
        {
            public int size; public float spacing; public P start, finish;
            public Segment[] walls, hurdles; public P[] coins; public Segment gate;
        }

        [MenuItem("Labirin Lompat/1. Siapkan Import Model")]
        public static void PrepareModels()
        {
            if (!AssetDatabase.IsValidFolder(Root + "/Models"))
                throw new InvalidOperationException("Salin folder LabirinLompat lengkap ke Assets terlebih dahulu.");
            foreach (string path in Directory.GetFiles(Root + "/Models", "*.fbx"))
            {
                string assetPath = path.Replace('\\', '/');
                var importer = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                if (importer == null) continue;
                importer.globalScale = 1f;
                importer.useFileScale = true;
                importer.addCollider = false;
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                bool isCharacter = Path.GetFileNameWithoutExtension(assetPath) == "Character";
                importer.importAnimation = isCharacter;
                importer.animationType = isCharacter ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
                if (isCharacter)
                {
                    importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                    importer.animationCompression = ModelImporterAnimationCompression.Off;
                    var defaults = importer.defaultClipAnimations;
                    if (defaults.Length == 0)
                        throw new InvalidOperationException("Character.fbx tidak berisi animasi. Ekspor kembali dengan Bake Animation aktif.");
                    string take = defaults[0].takeName;
                    float offset = defaults[0].firstFrame;
                    importer.clipAnimations = new[]
                    {
                        Clip("Idle", take, offset + 0, offset + 29, true),
                        Clip("Walk", take, offset + 40, offset + 64, true),
                        Clip("Jump", take, offset + 75, offset + 99, false)
                    };
                }
                importer.SaveAndReimport();
            }
            Debug.Log("Import model siap. Lanjutkan Labirin Lompat > 2. Buat Dua Scene.");
        }

        static ModelImporterClipAnimation Clip(string name, string take, float from, float to, bool loop)
        {
            return new ModelImporterClipAnimation
            {
                name = name, takeName = take, firstFrame = from, lastFrame = to,
                loopTime = loop, loopPose = loop,
                lockRootRotation = true, lockRootHeightY = true, lockRootPositionXZ = true,
                keepOriginalOrientation = true, keepOriginalPositionY = true, keepOriginalPositionXZ = true
            };
        }

        [MenuItem("Labirin Lompat/2. Buat Dua Scene")]
        public static void BuildScenes()
        {
            if (EditorApplication.isPlaying)
                throw new InvalidOperationException("Hentikan Play Mode terlebih dahulu.");
            if (GraphicsSettings.currentRenderPipeline != null)
                throw new InvalidOperationException("Paket ini memakai template 3D Core Built-in. Gunakan proyek Built-in, bukan URP/HDRP.");
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (AssetDatabase.IsValidFolder(Generated) &&
                !EditorUtility.DisplayDialog("Buat ulang hasil generator?",
                    "Folder Generated akan dibuat ulang. Simpan modifikasi scene Anda di luar folder Generated sebelum melanjutkan.",
                    "Buat ulang", "Batal")) return;
            // Hanya area hasil generator sendiri; file Models/Scripts/Data tidak dihapus.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (AssetDatabase.IsValidFolder(Generated)) AssetDatabase.DeleteAsset(Generated);
            Directory.CreateDirectory(Generated + "/Materials");
            Directory.CreateDirectory(Generated + "/Scenes");
            Directory.CreateDirectory(Generated + "/Animations");
            AssetDatabase.Refresh();
            ConfigureLayers();
            CreateMaterials();
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/Data/MazeLayout.json");
            if (json == null) throw new InvalidOperationException("Data/MazeLayout.json tidak ditemukan.");
            Layout layout = JsonUtility.FromJson<Layout>(json.text);
            RuntimeAnimatorController controller = CreateController();
            BuildGame(layout, controller);
            BuildMainMenu();
            string menu = Generated + "/Scenes/MainMenu.unity";
            string game = Generated + "/Scenes/Game.unity";
            EditorBuildSettings.scenes = new[] {new EditorBuildSettingsScene(menu, true), new EditorBuildSettingsScene(game, true)};
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(menu);
            Debug.Log("Dua scene selesai. Atur Active Input Handling ke Input Manager (Old) atau Both, lalu tekan Play.");
        }

        static void ConfigureLayers()
        {
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tagManager.FindProperty("layers");
            foreach (var item in new[] {new {index=SolidLayer, name="Ground"}, new {index=PlayerLayer, name="Player"}})
            {
                var entry = layers.GetArrayElementAtIndex(item.index);
                if (!string.IsNullOrEmpty(entry.stringValue) && entry.stringValue != item.name)
                    throw new InvalidOperationException("Layer " + item.index + " telah digunakan. Jalankan generator pada proyek baru.");
                entry.stringValue = item.name;
            }
            tagManager.ApplyModifiedProperties();
            Physics.gravity = new Vector3(0, -9.81f, 0);
        }

        static void CreateMaterials()
        {
            materials.Clear();
            string[] names = {"Teal","Cream","Orange","Gold","Red","Green","Skin","Shirt","Pants","Hair","White","Black"};
            string[] hexes = {"26B59D","E4D3AE","FF8B18","FFCC32","D73C35","83C73C","E8AE7C","21A995","24364F","292B32","EEF3F7","171D24"};
            for(int i=0; i<names.Length; i++)
            {
                Color color; ColorUtility.TryParseHtmlString("#" + hexes[i], out color);
                var material = new Material(Shader.Find("Standard")) {name=names[i], color=color};
                material.SetFloat("_Glossiness", .1f);
                if(names[i] == "Gold") material.SetFloat("_Metallic", .35f);
                AssetDatabase.CreateAsset(material, Generated + "/Materials/" + names[i] + ".mat");
                materials.Add(names[i], material);
            }
            var friction = new PhysicMaterial("PlayerNoFriction")
            {
                dynamicFriction=0f, staticFriction=0f, bounciness=0f,
                frictionCombine=PhysicMaterialCombine.Minimum, bounceCombine=PhysicMaterialCombine.Minimum
            };
            AssetDatabase.CreateAsset(friction, Generated + "/PlayerNoFriction.physicMaterial");
        }

        static GameObject Model(string name, Transform parent, Vector3 position, float rotationY=0)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/" + name + ".fbx");
            if(source == null) throw new InvalidOperationException("Model tidak ditemukan: " + name);
            var wrapper = new GameObject(name);
            if(parent != null) wrapper.transform.SetParent(parent, false);
            wrapper.transform.localPosition = position;
            wrapper.transform.localRotation = Quaternion.Euler(0,rotationY,0);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            instance.transform.SetParent(wrapper.transform, false);
            instance.name = name + "Model";
            foreach(var renderer in instance.GetComponentsInChildren<Renderer>(true))
            {
                var slots = renderer.sharedMaterials;
                for(int i=0;i<slots.Length;i++)
                {
                    string key = slots[i] != null ? slots[i].name.Split(' ')[0].Split('.')[0] : "Cream";
                    if(materials.TryGetValue(key,out Material replacement)) slots[i] = replacement;
                }
                renderer.sharedMaterials = slots;
            }
            return wrapper;
        }

        static BoxCollider Solid(GameObject go, Vector3 size, Vector3 center)
        {
            go.layer = SolidLayer;
            var collider = go.AddComponent<BoxCollider>(); collider.size=size; collider.center=center;
            return collider;
        }

        static RuntimeAnimatorController CreateController()
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(Root + "/Models/Character.fbx")
                .OfType<AnimationClip>().Where(c=>!c.name.StartsWith("__preview__")).ToArray();
            foreach(string wanted in new[]{"Idle","Walk","Jump"})
                if(!clips.Any(c=>c.name==wanted)) throw new InvalidOperationException("Klip " + wanted + " tidak ada. Jalankan langkah 1. Siapkan Import Model.");
            var controller=AnimatorController.CreateAnimatorControllerAtPath(Generated + "/Animations/Character.controller");
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Grounded", AnimatorControllerParameterType.Bool);
            var sm=controller.layers[0].stateMachine;
            var idle=sm.AddState("Idle",new Vector3(200,50)); idle.motion=clips.First(c=>c.name=="Idle");
            var walk=sm.AddState("Walk",new Vector3(450,50)); walk.motion=clips.First(c=>c.name=="Walk");
            var jump=sm.AddState("Jump",new Vector3(300,200)); jump.motion=clips.First(c=>c.name=="Jump");
            sm.defaultState=idle;
            var iw=Transition(idle,walk); iw.AddCondition(AnimatorConditionMode.Greater,.1f,"Speed"); iw.AddCondition(AnimatorConditionMode.If,0,"Grounded");
            var wi=Transition(walk,idle); wi.AddCondition(AnimatorConditionMode.Less,.1f,"Speed"); wi.AddCondition(AnimatorConditionMode.If,0,"Grounded");
            var any=sm.AddAnyStateTransition(jump); any.hasExitTime=false; any.duration=.05f; any.canTransitionToSelf=false;
            any.AddCondition(AnimatorConditionMode.IfNot,0,"Grounded");
            var ji=Transition(jump,idle); ji.AddCondition(AnimatorConditionMode.If,0,"Grounded"); ji.AddCondition(AnimatorConditionMode.Less,.1f,"Speed");
            var jw=Transition(jump,walk); jw.AddCondition(AnimatorConditionMode.If,0,"Grounded"); jw.AddCondition(AnimatorConditionMode.Greater,.1f,"Speed");
            return controller;
        }
        static AnimatorStateTransition Transition(AnimatorState from, AnimatorState to)
        {
            var t=from.AddTransition(to); t.hasExitTime=false; t.duration=.08f; return t;
        }

        static void Lighting()
        {
            RenderSettings.ambientMode=AmbientMode.Flat;
            RenderSettings.ambientLight=new Color(.74f,.79f,.84f);
            var light=new GameObject("Directional Light").AddComponent<Light>();
            light.type=LightType.Directional; light.intensity=1.05f; light.shadows=LightShadows.Soft;
            light.transform.rotation=Quaternion.Euler(45,-25,0);
        }
        static Camera CameraAt(Vector3 position, Vector3 target, float size)
        {
            var go=new GameObject("Main Camera"); go.tag="MainCamera";
            var c=go.AddComponent<Camera>(); go.AddComponent<AudioListener>();
            c.orthographic=true; c.orthographicSize=size; c.nearClipPlane=.1f; c.farClipPlane=100f;
            c.clearFlags=CameraClearFlags.SolidColor; c.backgroundColor=new Color(.59f,.77f,.90f);
            c.transform.position=position; c.transform.LookAt(target); return c;
        }
        static void BuildGame(Layout layout, RuntimeAnimatorController controller)
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            Lighting(); CameraAt(new Vector3(0,25,-12),new Vector3(0,0,0),10.8f);
            var environment=new GameObject("Environment").transform;
            var floor=Model("Floor",environment,Vector3.zero);
            Solid(floor,new Vector3(16.4f,.3f,16.4f),new Vector3(0,-.15f,0));
            foreach(var s in layout.walls)
            {
                var go=Model("Wall",environment,s.position.V,s.rotationY);
                Solid(go,new Vector3(3.2f,2.8f,.28f),new Vector3(0,1.4f,0));
            }
            foreach(var s in layout.hurdles)
            {
                var go=Model("Hurdle",environment,s.position.V,s.rotationY);
                Solid(go,new Vector3(2.92f,.45f,.28f),new Vector3(0,.225f,0));
            }
            Model("StartTile",environment,layout.start.V);
            Model("FinishTile",environment,layout.finish.V);
            var frame=Model("GateFrame",environment,layout.gate.position.V,layout.gate.rotationY);
            foreach(float x in new[]{-1.53f,1.53f})
            {
                var col=frame.AddComponent<BoxCollider>();col.center=new Vector3(x,1.4f,0);col.size=new Vector3(.14f,2.8f,.36f);
            }
            var beam=frame.AddComponent<BoxCollider>();beam.center=new Vector3(0,2.9f,0);beam.size=new Vector3(3.2f,.2f,.36f);
            frame.layer=SolidLayer;
            var door=Model("GateDoor",environment,layout.gate.position.V,layout.gate.rotationY);
            Solid(door,new Vector3(2.92f,2.7f,.18f),new Vector3(0,1.35f,0));
            var doorBody=door.AddComponent<Rigidbody>();doorBody.isKinematic=true;doorBody.useGravity=false;
            doorBody.interpolation=RigidbodyInterpolation.Interpolate;
            var gate=door.AddComponent<GateController>();

            var player=new GameObject("Player"); player.layer=PlayerLayer;
            player.transform.position=layout.start.V+Vector3.up*.03f;
            var capsule=player.AddComponent<CapsuleCollider>();capsule.radius=.27f;capsule.height=1.85f;capsule.center=new Vector3(0,.925f,0);
            capsule.sharedMaterial=AssetDatabase.LoadAssetAtPath<PhysicMaterial>(Generated+"/PlayerNoFriction.physicMaterial");
            var body=player.AddComponent<Rigidbody>();body.mass=1;body.useGravity=true;body.isKinematic=false;body.drag=0;
            body.constraints=RigidbodyConstraints.FreezeRotation;body.interpolation=RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;
            var visualDirection=new GameObject("VisualDirection").transform;visualDirection.SetParent(player.transform,false);
            var character=Model("Character",visualDirection,Vector3.zero);
            var animator=character.GetComponentInChildren<Animator>();
            if(animator==null) animator=character.transform.GetChild(0).gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController=controller;animator.applyRootMotion=false;animator.cullingMode=AnimatorCullingMode.AlwaysAnimate;
            var motor=player.AddComponent<PlayerMotor>();motor.visualDirection=visualDirection;motor.animator=animator;
            motor.groundMask=1<<SolidLayer;

            var manager=new GameObject("GameManager").AddComponent<GameManager>();manager.gate=gate;manager.player=motor;
            manager.requiredCoins=layout.coins.Length;
            foreach(var p in layout.coins)
            {
                var coin=Model("Coin",environment,p.V);
                var trigger=coin.AddComponent<SphereCollider>();trigger.radius=.42f;trigger.isTrigger=true;
                var pickup=coin.AddComponent<CoinPickup>();pickup.manager=manager;pickup.visual=coin.transform.GetChild(0);
            }
            var finish=new GameObject("FinishZone");finish.transform.position=layout.finish.V;
            var finishTrigger=finish.AddComponent<BoxCollider>();finishTrigger.isTrigger=true;
            finishTrigger.center=new Vector3(0,.5f,0);finishTrigger.size=new Vector3(1.7f,1f,1.7f);
            finish.AddComponent<FinishZone>().manager=manager;
            CreateGameUI(manager);
            EditorSceneManager.SaveScene(scene,Generated+"/Scenes/Game.unity");
        }

        static Font uiFont;
        static Canvas Canvas()
        {
            uiFont=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            var canvas=go.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=go.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            new GameObject("EventSystem",typeof(EventSystem),typeof(StandaloneInputModule));
            return canvas;
        }
        static RectTransform Rect(string name,Transform parent,Vector2 anchor,Vector2 position,Vector2 size)
        {
            var rect=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent,false);rect.anchorMin=anchor;rect.anchorMax=anchor;rect.pivot=new Vector2(.5f,.5f);
            rect.anchoredPosition=position;rect.sizeDelta=size;return rect;
        }
        static Text Label(string name,string value,Transform parent,Vector2 anchor,Vector2 position,Vector2 size,int fontSize=28)
        {
            var rect=Rect(name,parent,anchor,position,size);
            var text=rect.gameObject.AddComponent<Text>();text.font=uiFont;text.text=value;text.fontSize=fontSize;
            text.color=parent.GetComponent<Image>() != null ? Color.white : new Color(.07f,.14f,.23f);
            text.alignment=TextAnchor.MiddleCenter;text.raycastTarget=false;
            text.horizontalOverflow=HorizontalWrapMode.Wrap;text.verticalOverflow=VerticalWrapMode.Overflow;
            return text;
        }
        static GameObject Panel(string name,Transform parent,Vector2 size)
        {
            var rect=Rect(name,parent,new Vector2(.5f,.5f),Vector2.zero,size);
            rect.gameObject.AddComponent<Image>().color=new Color(.06f,.12f,.2f,.97f);
            return rect.gameObject;
        }
        static Button Button(string name,string text,Transform parent,Vector2 anchor,Vector2 position,Vector2 size,UnityAction action)
        {
            var rect=Rect(name,parent,anchor,position,size);
            var image=rect.gameObject.AddComponent<Image>();image.color=new Color(.05f,.5f,.43f);
            var button=rect.gameObject.AddComponent<UnityEngine.UI.Button>();button.targetGraphic=image;
            UnityEventTools.AddPersistentListener(button.onClick,action);
            var label=Label("Label",text,rect,new Vector2(.5f,.5f),Vector2.zero,size,28);
            return button;
        }
        static void CreateGameUI(GameManager manager)
        {
            var canvas=Canvas().transform;
            manager.coinText=Label("CoinText","Koin: 0/6",canvas,new Vector2(0,1),new Vector2(180,-65),new Vector2(320,80),36);
            manager.statusText=Label("StatusText","Ambil 6 koin dan lompati rintangan.",canvas,new Vector2(.5f,1),new Vector2(0,-60),new Vector2(950,80),30);
            Label("Controls","WASD / Panah: Gerak    Spasi: Lompat    R: Kembali ke awal",canvas,new Vector2(.5f,0),new Vector2(0,48),new Vector2(1250,60),26);
            Button("MenuButton","MENU",canvas,new Vector2(1,1),new Vector2(-120,-60),new Vector2(190,65),manager.BackToMenu);
            var panel=Panel("WinPanel",canvas,new Vector2(700,390));manager.winPanel=panel;
            manager.resultText=Label("ResultText","BERHASIL!",panel.transform,new Vector2(.5f,.5f),new Vector2(0,80),new Vector2(650,140),40);
            Button("RestartButton","MAIN LAGI",panel.transform,new Vector2(.5f,.5f),new Vector2(-170,-105),new Vector2(285,75),manager.RestartGame);
            Button("BackButton","MENU",panel.transform,new Vector2(.5f,.5f),new Vector2(170,-105),new Vector2(285,75),manager.BackToMenu);
            panel.SetActive(false);
        }
        static void BuildMainMenu()
        {
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            Lighting();CameraAt(new Vector3(0,2,-6),new Vector3(0,1,0),3.5f);
            // Model dekorasi ditempatkan di sisi kiri, UI di sisi kanan.
            var character=Model("Character",null,new Vector3(-2.3f,0,0),180);
            var decorationAnimator=character.GetComponentInChildren<Animator>();
            if(decorationAnimator!=null) UnityEngine.Object.DestroyImmediate(decorationAnimator);
            var menu=new GameObject("MenuController").AddComponent<MainMenu>();
            var canvas=Canvas().transform;
            Label("Title","LABIRIN LOMPAT",canvas,new Vector2(.5f,.5f),new Vector2(300,300),new Vector2(1000,120),64);
            Label("Subtitle","Kumpulkan koin, lompati balok, buka gerbang.",canvas,new Vector2(.5f,.5f),new Vector2(300,205),new Vector2(900,70),27);
            Button("PlayButton","MULAI",canvas,new Vector2(.5f,.5f),new Vector2(300,75),new Vector2(420,85),menu.PlayGame);
            Button("HelpButton","CARA MAIN",canvas,new Vector2(.5f,.5f),new Vector2(300,-35),new Vector2(420,85),menu.ShowHelp);
            Button("QuitButton","KELUAR",canvas,new Vector2(.5f,.5f),new Vector2(300,-145),new Vector2(420,85),menu.QuitGame);
            var help=Panel("HelpPanel",canvas,new Vector2(1080,620));menu.helpPanel=help;
            Label("HelpText","CARA MAIN\n\nWASD / Panah: Bergerak\nSpasi: Melompat (saat menyentuh tanah)\nR: Kembali ke titik awal, koin tetap tersimpan\nEsc: Kembali ke menu\n\nAmbil 6 koin, tunggu gerbang terbuka, lalu capai bendera finish.",help.transform,new Vector2(.5f,.5f),new Vector2(0,45),new Vector2(1000,450),29);
            Button("CloseHelp","TUTUP",help.transform,new Vector2(.5f,.5f),new Vector2(0,-235),new Vector2(350,75),menu.HideHelp);
            help.SetActive(false);
            EditorSceneManager.SaveScene(scene,Generated+"/Scenes/MainMenu.unity");
        }
    }
}
