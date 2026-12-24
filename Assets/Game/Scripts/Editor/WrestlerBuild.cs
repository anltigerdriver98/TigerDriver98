using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// u59 (24/12/2026): GIẢM DUNG LƯỢNG KHI PHÁT HÀNH. Menu "Wrestling" trên thanh menu Unity.
// 1. Cài đặt build gọn: chạy MỘT LẦN khi mở dự án (nén LZ4HC, cắt code không dùng, bỏ 3 gói không dùng, đưa 10 ảnh cũ vào Thùng rác).
// 2. Ảnh: thu nhỏ lúc nhập (WrestlerTexSize ở cuối file), ảnh gốc không đổi.
// 3. File đòn: Resources/Moves/*.txt -> *.bytes (nhỏ khoảng 1/5), bản chữ chuyển sang Assets/Game/MovesSrc~. Xuất đòn từ Blender vẫn vào Resources/Moves/*.txt như cũ, Unity tự đổi.
[InitializeOnLoad]
public class WrestlerBuild : AssetPostprocessor
{
    const string Moves = "Assets/Game/Resources/Moves/", Src = "Assets/Game/MovesSrc~/", Mark = "wrestling_build_setup";
    const string PantsTex = "Assets/Game/Resources/Characters/Pants/Textures/";
    static readonly string[] OldTex = { "T_Pants_Baggy_Knee_ID", "T_Pants_Baggy_Long_ID", "T_Pants_Baggy_MidThigh_ID", "T_Pants_Baggy_Short_ID", "T_Pants_Tight_Knee_ID",
        "T_Pants_Tight_Long_ID", "T_Pants_Tight_MidThigh_ID", "T_Pants_Tight_Short_ID", "T_Pants_Tight_Trunks_ID", "PAT_Misawa" };
    static readonly string[] OldPackages = { "com.unity.visualscripting", "com.unity.timeline", "com.unity.ai.navigation" };

    static WrestlerBuild()
    {
        BuildPlayerWindow.RegisterBuildPlayerHandler(o =>
        {
            if (o.target != BuildTarget.WebGL) o.options |= BuildOptions.CompressWithLz4HC;   // nút Build thường của Unity cũng được nén
            BuildPlayerWindow.DefaultBuildMethods.BuildPlayer(o);
        });
        EditorApplication.playModeStateChanged += s => { if (s == PlayModeStateChange.EnteredEditMode) Later(); };
        Later();
    }

    static bool queued;
    static void Later()
    {
        if (queued) return;
        queued = true;
        EditorApplication.delayCall += Work;
    }
    static void Work()
    {
        queued = false;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;                       // hết Play sẽ làm
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Later(); return; }
        ConvertMoves();
        if (EditorUserSettings.GetConfigValue(Mark) != "1") Setup();
    }

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        foreach (var p in imported) if (p.StartsWith(Moves) && p.EndsWith(".txt")) { Later(); return; }
    }

    // ---------- File đòn: chữ -> nhị phân ----------
    [MenuItem("Wrestling/Đổi file đòn sang dạng gọn")]
    static void ConvertMoves()
    {
        if (!Directory.Exists(Moves)) return;
        int ok = 0; long a = 0, b = 0;
        foreach (var path in Directory.GetFiles(Moves, "*.txt"))
        {
            string text = File.ReadAllText(path);
            if (!text.StartsWith("BAKED")) continue;      // CtrMap, LockMap: giữ dạng chữ
            string name = Path.GetFileNameWithoutExtension(path), keep = Src + name + ".txt";
            try
            {
                var bin = Encode(text);
                File.WriteAllBytes(Moves + name + ".bytes", bin);
                Directory.CreateDirectory(Src);
                File.Copy(path, keep, true);
                if (new FileInfo(keep).Length != new FileInfo(path).Length) throw new IOException("chép bản chữ không đủ");
                a += new FileInfo(path).Length; b += bin.Length; ok++;
                File.Delete(path);
                if (File.Exists(path + ".meta")) File.Delete(path + ".meta");
            }
            catch (System.Exception e) { Debug.LogWarning("[Đòn] Không đổi được " + name + ", giữ file chữ: " + e.Message); }
        }
        if (ok == 0) return;
        AssetDatabase.Refresh();
        Debug.Log("[Đòn] Đã đổi " + ok + " file đòn sang dạng gọn: " + MB((ulong)a) + " -> " + MB((ulong)b) + ". Bản chữ nằm ở " + Src);
    }

    public static byte[] Encode(string text)
    {
        var m = BakedMove.Parse(text);
        var ms = new MemoryStream(); var w = new BinaryWriter(ms);
        w.Write(new[] { (byte)'W', (byte)'M', (byte)'B', (byte)'1', checked((byte)m.fps) });
        w.Write(checked((ushort)m.frames)); w.Write(m.h0);
        int n = m.frames;
        for (int c = 0; c < 2; c++)
        {
            int nb = m.bones[c].Length, ch = 3 + nb * 3;
            w.Write(checked((byte)nb));
            foreach (var s in m.bones[c]) { var t = System.Text.Encoding.ASCII.GetBytes(s); w.Write(checked((byte)t.Length)); w.Write(t); }
            var v = new ushort[ch * n];
            for (int f = 0; f < n; f++)
            {
                for (int k = 0; k < 3; k++) v[k * n + f] = (ushort)checked((short)Mathf.RoundToInt(m.pelvis[c][f][k] * BakedMove.PosScale));
                for (int k = 0; k < nb; k++)
                {
                    var q = m.rot[c][f * nb + k];
                    float len = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
                    int big = 0;
                    for (int j = 1; j < 4; j++) if (Mathf.Abs(q[j]) > Mathf.Abs(q[big])) big = j;
                    float sg = (q[big] < 0f ? -1f : 1f) / Mathf.Max(1e-6f, len);
                    int at = (3 + k * 3) * n + f, d = 0;
                    for (int j = 0; j < 4; j++)
                    {
                        if (j == big) continue;
                        int u = Mathf.Clamp(Mathf.RoundToInt((q[j] * sg / BakedMove.RotRange + 1f) * 16383.5f), 0, 32767);
                        int bit = d == 0 ? big & 1 : d == 1 ? big >> 1 : 0;
                        v[at + d * n] = (ushort)(u << 1 | bit);
                        d++;
                    }
                }
            }
            var lo = new byte[v.Length]; var hi = new byte[v.Length];
            for (int k = 0; k < ch; k++)
            {
                ushort prev = 0;
                for (int f = 0; f < n; f++) { int i = k * n + f; ushort d = (ushort)(v[i] - prev); prev = v[i]; lo[i] = (byte)d; hi[i] = (byte)(d >> 8); }
            }
            w.Write(lo); w.Write(hi);
        }
        w.Flush();
        return ms.ToArray();
    }

    // ---------- Cài đặt một lần ----------
    static void Setup()
    {
        EditorUserSettings.SetConfigValue(Mark, "1");
        // Cắt phần thư viện không dùng (code của game được giữ nguyên: Assets/Game/link.xml)
        foreach (var t in new[] { NamedBuildTarget.Standalone, NamedBuildTarget.Android, NamedBuildTarget.WebGL }) PlayerSettings.SetManagedStrippingLevel(t, ManagedStrippingLevel.Medium);
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);     // điện thoại 64-bit bắt buộc
        foreach (var t in new[] { NamedBuildTarget.Android, NamedBuildTarget.WebGL }) PlayerSettings.SetIl2CppCodeGeneration(t, Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        // Ảnh cũ không còn dùng -> Thùng rác của máy (lấy lại được)
        int del = 0;
        foreach (var n in OldTex) if (File.Exists(PantsTex + n + ".png") && AssetDatabase.MoveAssetToTrash(PantsTex + n + ".png")) del++;
        AssetDatabase.SaveAssets();
        Debug.Log("[Build] Đã đặt cài đặt build gọn, đưa " + del + " ảnh cũ vào Thùng rác. Build bằng menu Wrestling, hoặc nút Build như thường.");
        // Gói không dùng (làm cuối vì Unity sẽ nạp lại code)
        var info = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages();
        var rm = OldPackages.Where(p => info.Any(i => i.name == p && i.isDirectDependency)).ToArray();
        if (rm.Length > 0) { UnityEditor.PackageManager.Client.AddAndRemove(null, rm); Debug.Log("[Build] Gỡ gói không dùng: " + string.Join(", ", rm)); }
    }

    // ---------- Build + báo cáo dung lượng ----------
    [MenuItem("Wrestling/Build Windows")] static void BuildWin() => Build(BuildTarget.StandaloneWindows64, "Windows/" + PlayerSettings.productName + ".exe");
    [MenuItem("Wrestling/Build Web")] static void BuildWeb() => Build(BuildTarget.WebGL, "Web");
    [MenuItem("Wrestling/Build Android (APK)")] static void BuildApk() => Build(BuildTarget.Android, "Android/" + PlayerSettings.productName + ".apk");

    static void Build(BuildTarget t, string file)
    {
        var g = BuildPipeline.GetBuildTargetGroup(t);
        if (!BuildPipeline.IsBuildTargetSupported(g, t)) { EditorUtility.DisplayDialog("Build", "Unity trên máy này chưa cài phần build cho " + t + ". Mở Unity Hub > Installs > Add modules để cài.", "OK"); return; }
        ConvertMoves();
        string path = "Build/" + file;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = path, target = t, targetGroup = g,
            options = t == BuildTarget.WebGL ? BuildOptions.None : BuildOptions.CompressWithLz4HC
        });
        if (r.summary.result != BuildResult.Succeeded) { Debug.LogError("[Build] " + r.summary.result + " - " + r.summary.totalErrors + " lỗi"); return; }
        var all = new List<KeyValuePair<string, ulong>>(); var by = new Dictionary<string, ulong>();
        foreach (var pa in r.packedAssets)
            foreach (var c in pa.contents)
            {
                string p = string.IsNullOrEmpty(c.sourceAssetPath) ? "(Unity)" : c.sourceAssetPath;
                all.Add(new KeyValuePair<string, ulong>(p, c.packedSize));
                string dir = p.StartsWith("Assets/Game/Resources/") ? string.Join("/", p.Substring(22).Split('/').Reverse().Skip(1).Reverse()) : p.StartsWith("Assets/") ? "Assets khác" : "Unity + gói";
                by.TryGetValue(dir, out var s); by[dir] = s + c.packedSize;
            }
        string rep = "[Build] XONG " + t + ": " + MB(r.summary.totalSize) + " tại " + Path.GetFullPath(path) + "\nTheo nhóm (chưa nén):\n"
            + string.Join("\n", by.OrderByDescending(k => k.Value).Select(k => "  " + MB(k.Value) + "  " + k.Key))
            + "\n25 món nặng nhất (chưa nén):\n"
            + string.Join("\n", all.GroupBy(k => k.Key).Select(k => new KeyValuePair<string, ulong>(k.Key, (ulong)k.Sum(x => (long)x.Value))).OrderByDescending(k => k.Value).Take(25).Select(k => "  " + MB(k.Value) + "  " + k.Key));
        File.WriteAllText("Build/BaoCaoDungLuong_" + t + ".txt", rep);
        Debug.Log(rep);
        EditorUtility.RevealInFinder(path);
    }
    static string MB(ulong b) => (b / 1048576f).ToString("0.0") + " MB";
}

// Kích thước ảnh trong game (ảnh gốc trong thư mục giữ nguyên). Tách riêng khỏi WrestlerAssetImport để chỉ ảnh phải nhập lại, không phải mô hình.
public class WrestlerTexSize : AssetPostprocessor
{
    public override uint GetVersion() => 1;
    public override int GetPostprocessOrder() => 100;     // sau WrestlerAssetImport
    void OnPreprocessTexture()
    {
        const string C = "Assets/Game/Resources/Characters/";
        if (!assetPath.StartsWith(C)) return;
        var ti = (TextureImporter)assetImporter;
        string n = Path.GetFileNameWithoutExtension(assetPath);
        if (assetPath.StartsWith(C + "Pants/Textures/") && (n.StartsWith("MAT_") || n.StartsWith("PAT_"))) ti.maxTextureSize = 1024;   // game tô quần ở 1024
        else if (assetPath.StartsWith(C + "Head/Textures/Paint_")) ti.maxTextureSize = 512;
        else if (n.StartsWith("T_Mask_") && n.EndsWith("_ID") && new FileInfo(assetPath).Length < 10000) ti.maxTextureSize = 32;         // ảnh một màu
    }
}
