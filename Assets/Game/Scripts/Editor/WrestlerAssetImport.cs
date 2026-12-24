using UnityEditor;
using UnityEngine;

// Tự cài đặt import cho nhân vật 3D và hoạt ảnh trong Assets/Game/Resources.
public class WrestlerAssetImport : AssetPostprocessor
{
    static readonly string[] FlatHair = { "Hair_Undercut", "Hair_MohawkWarrior", "Hair_DreadTopknot", "Hair_RockerMullet", "Hair_SpikyQuiff", "Hair_ManBun", "Hair_ClassicAfro", "Hair_SpikyPunk", "Hair_SlickedNape", "Hair_PunkFringe", "Hair_Cornrows", "Hair_WarriorFlow", "Hair_BuzzFade", "Hair_SideSwept", "Hair_Executive", "Hair_TexturedQuiff", "Hair_TexturedQuiffWide" };
    const string Root = "Assets/Game/Resources/";

    public override uint GetVersion() => 7;   // u49: + áo / giày; u52: + phụ kiện; u58: tóc đợt 3 giữ mặt phẳng

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Root)) return;
        var mi = (ModelImporter)assetImporter;
        bool part = assetPath.Contains("/Characters/Head/") || assetPath.Contains("/Characters/Pants/")   // u38 đầu, u40 quần
                 || assetPath.Contains("/Characters/Tops/") || assetPath.Contains("/Characters/Boots/")   // u49 áo, giày
                 || assetPath.Contains("/Characters/Accessories/");   // u52 phụ kiện tay / chân
        bool hair = assetPath.Contains("/Hair/") || part;   // bộ phận rời cài giống tóc cũ (Generic, không Avatar)
        bool anim = assetPath.Contains("/Animations/");

        mi.animationType = hair ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.Human;
        mi.avatarSetup = hair ? ModelImporterAvatarSetup.NoAvatar : ModelImporterAvatarSetup.CreateFromThisModel;
        mi.optimizeGameObjects = false;
        mi.importAnimation = anim;
        // u32: file có dáng người (Superhero_Male_Builds) lấy blendshape; u38: cả bộ phận đầu (Thin.., Eye_Big.., Lift1/2, Layer2)
        mi.importBlendShapes = assetPath.Contains("_Builds") || part;   // u40: quần có Thin/Muscular/Fat/Obese
        if (mi.importBlendShapes) mi.importBlendShapeNormals = ModelImporterNormals.Calculate;
        // u58: 17 kiểu tóc đợt 3 là khối mặt phẳng, cạnh gắt: giữ normal của Blender, đổi dáng người cũng không làm mượt lại
        string n = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        if (assetPath.Contains("/Characters/Head/") && System.Array.IndexOf(FlatHair, n) >= 0)
        {
            mi.importNormals = ModelImporterNormals.Import;
            mi.importBlendShapeNormals = ModelImporterNormals.None;
        }
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
    }

    // u38: ảnh mắt / mặt nạ / nếp nhăn: code đọc pixel để tô màu -> bật Read/Write, không nén; ảnh mask/ID không dùng sRGB
    void OnPreprocessTexture()
    {
        var ti = (TextureImporter)assetImporter;
        // u41: ảnh chất liệu / hoạ tiết quần (xám): 1 kênh (R8), đọc được, không nén, không mipmap, không sRGB (code tự tính màu)
        if (assetPath.StartsWith(PantsTex))
        {
            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            st.textureType = TextureImporterType.SingleChannel;
            st.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
            ti.SetTextureSettings(st);
            ti.isReadable = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.sRGBTexture = false;
            ti.maxTextureSize = 2048;
            return;
        }
        if (!assetPath.StartsWith(Root + "Characters/Head/Textures/")) return;
        ti.isReadable = true;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.mipmapEnabled = false;
        string n = System.IO.Path.GetFileNameWithoutExtension(assetPath);
        ti.sRGBTexture = !(n.EndsWith("_Mask") || n.EndsWith("_ID"));
    }

    // u41: danh sách ảnh MAT_xxx / PAT_xxx của quần -> Resources/Characters/Pants/PantsTex.txt (game đọc để biết có những chất liệu / hoạ tiết nào).
    // Thêm / xoá / đổi tên ảnh trong thư mục là danh sách tự cập nhật.
    const string PantsTex = Root + "Characters/Pants/Textures/";
    const string PantsList = Root + "Characters/Pants/PantsTex.txt";
    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        bool touch = false;
        foreach (var a in new[] { imported, deleted, moved, movedFrom })
            foreach (var p in a)
                if (p.StartsWith(PantsTex) && (p.Contains("/MAT_") || p.Contains("/PAT_"))) touch = true;
        if (!touch) return;
        var names = new System.Collections.Generic.List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { PantsTex.TrimEnd('/') }))
        {
            string n = System.IO.Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(guid));
            if (n.StartsWith("MAT_") || n.StartsWith("PAT_")) names.Add(n);
        }
        names.Sort(System.StringComparer.Ordinal);
        string text = "# Tự ghi bởi Editor/WrestlerAssetImport.cs - danh sách ảnh chất liệu (MAT_) / hoạ tiết (PAT_) của quần\n" + string.Join("\n", names) + "\n";
        string full = System.IO.Path.Combine(System.IO.Directory.GetCurrentDirectory(), PantsList);
        string old = System.IO.File.Exists(full) ? System.IO.File.ReadAllText(full) : null;
        if (old == text) return;
        System.IO.File.WriteAllText(full, text, new System.Text.UTF8Encoding(false));
        AssetDatabase.ImportAsset(PantsList);
        Debug.Log("[Quần] Cập nhật danh sách chất liệu / hoạ tiết: " + names.Count + " ảnh");
    }

    void OnPreprocessAnimation()
    {
        if (!assetPath.StartsWith(Root + "Animations/")) return;
        var mi = (ModelImporter)assetImporter;
        var clips = mi.defaultClipAnimations;
        for (int i = 0; i < clips.Length; i++)
        {
            var c = clips[i];
            bool loop = c.name.Contains("_Loop") || c.name.EndsWith("Sword_Idle");
            c.loopTime = loop;
            c.lockRootRotation = true;
            c.lockRootHeightY = true;
            c.lockRootPositionXZ = true;
            c.keepOriginalOrientation = false; // xoay theo hướng thân người -> mặt luôn nhìn về phía trước
            c.keepOriginalPositionY = true;
            c.keepOriginalPositionXZ = true;
            clips[i] = c;
        }
        mi.clipAnimations = clips;
    }
}
