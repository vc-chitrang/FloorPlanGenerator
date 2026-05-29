using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace FloorPlanWallGen
{
    public class FloorPlanWallGeneratorWindow : EditorWindow
    {
        private const float KnownPlanWidthMetres  = 13.16f;
        private const float KnownPlanHeightMetres = 10.58f;
        private const string RootName = "GeneratedWalls";

        // Sprite
        private Sprite _sprite;

        // Wall detection
        private Color  _detectColor    = new Color32(0x5B, 0x5F, 0x63, 0xFF); // #5B5F63
        private string _detectColorHex = "5B5F63";
        private float  _minWallLength  = 0.05f;
        private float  _pixelsPerMetre = 0f;
        private bool   _overridePPM    = false;

        // Wall geometry
        private float _wallHeight    = 2.5f;
        private float _wallThickness = 0.15f;

        // Floor / Ceiling
        private bool  _generateFloor   = true;
        private bool  _generateCeiling = true;
        private float _floorThickness  = 0.1f;

        // Material colors
        private Color  _wallColor       = new Color32(0x5B, 0x5F, 0x63, 0xFF);
        private string _wallColorHex    = "5B5F63";
        private Color  _floorColor      = new Color32(0xC2, 0x99, 0x6B, 0xFF);
        private string _floorColorHex   = "C2996B";
        private Color  _ceilingColor    = new Color32(0xEB, 0xEB, 0xEB, 0xFF);
        private string _ceilingColorHex = "EBEBEB";

        private string _status = "Assign a floor plan sprite to begin.";
        private List<WallSegment> _previewSegments;

        [MenuItem("Window/Floor Plan/Wall Generator")]
        public static void ShowWindow()
        {
            var win = GetWindow<FloorPlanWallGeneratorWindow>("Wall Generator");
            win.minSize = new Vector2(380, 520);
        }

        private void OnGUI()
        {
            GUILayout.Label("Floor Plan Wall Generator", EditorStyles.boldLabel);
            EditorGUILayout.Space(4);

            // ── Sprite ────────────────────────────────────────────────────
            _sprite = (Sprite)EditorGUILayout.ObjectField(
                "Floor Plan Sprite", _sprite, typeof(Sprite), false);

            EditorGUILayout.Space(6);

            // ── Wall Detection ────────────────────────────────────────────
            GUILayout.Label("Wall Detection (exact pixel match)", EditorStyles.miniBoldLabel);
            ColorHexField("Detection Color", ref _detectColor, ref _detectColorHex);
            _minWallLength = EditorGUILayout.FloatField("Min Wall Length (m)", _minWallLength);

            _overridePPM = EditorGUILayout.Toggle("Override Pixels/Metre", _overridePPM);
            if (_overridePPM)
            {
                _pixelsPerMetre = EditorGUILayout.FloatField("Pixels Per Metre", _pixelsPerMetre);
            }
            else
            {
                float auto = _sprite != null ? _sprite.texture.width / KnownPlanWidthMetres : 0f;
                EditorGUI.BeginDisabledGroup(true);
                EditorGUILayout.FloatField("Pixels Per Metre (auto)", auto);
                EditorGUI.EndDisabledGroup();
            }

            EditorGUILayout.Space(6);

            // ── Wall Geometry ─────────────────────────────────────────────
            GUILayout.Label("Wall Geometry", EditorStyles.miniBoldLabel);
            _wallHeight    = EditorGUILayout.FloatField("Wall Height (m)",    _wallHeight);
            _wallThickness = EditorGUILayout.FloatField("Wall Thickness (m)", _wallThickness);

            EditorGUILayout.Space(6);

            // ── Material Colors ───────────────────────────────────────────
            GUILayout.Label("Material Colors (hex or picker)", EditorStyles.miniBoldLabel);
            ColorHexField("Wall Color",    ref _wallColor,    ref _wallColorHex);
            ColorHexField("Floor Color",   ref _floorColor,   ref _floorColorHex);
            ColorHexField("Ceiling Color", ref _ceilingColor, ref _ceilingColorHex);

            EditorGUILayout.Space(6);

            // ── Floor / Ceiling ───────────────────────────────────────────
            GUILayout.Label("Floor & Ceiling", EditorStyles.miniBoldLabel);
            _generateFloor   = EditorGUILayout.Toggle("Generate Floor",      _generateFloor);
            _generateCeiling = EditorGUILayout.Toggle("Generate Ceiling",    _generateCeiling);
            _floorThickness  = EditorGUILayout.FloatField("Slab Thickness (m)", _floorThickness);

            EditorGUILayout.Space(8);

            // ── Readable check ────────────────────────────────────────────
            if (_sprite != null && !_sprite.texture.isReadable)
            {
                EditorGUILayout.HelpBox(
                    "Texture is not readable. Click 'Fix Import Settings' to enable Read/Write.",
                    MessageType.Error);
                if (GUILayout.Button("Fix Import Settings"))
                    FixTextureImport(_sprite.texture);
                EditorGUILayout.HelpBox(_status, MessageType.None);
                return;
            }

            // ── Buttons row 1: Preview / Generate ─────────────────────────
            EditorGUILayout.BeginHorizontal();
            EditorGUI.BeginDisabledGroup(_sprite == null);
            if (GUILayout.Button("Preview Edges")) PreviewEdges();
            if (GUILayout.Button("Generate Walls")) GenerateWalls();
            EditorGUI.EndDisabledGroup();
            EditorGUILayout.EndHorizontal();

            // ── Buttons row 2: Clear ──────────────────────────────────────
            GUI.backgroundColor = new Color(1f, 0.55f, 0.55f);
            if (GUILayout.Button("Clear Generated Objects"))
                ClearGenerated();
            GUI.backgroundColor = Color.white;

            EditorGUILayout.Space(4);
            EditorGUILayout.HelpBox(_status, MessageType.None);
        }

        // ── Hex color field (picker + hex side by side) ───────────────────
        private static void ColorHexField(string label, ref Color color, ref string hex)
        {
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(label, GUILayout.Width(EditorGUIUtility.labelWidth - 4));

            Color picked = EditorGUILayout.ColorField(
                GUIContent.none, color, true, false, false,
                GUILayout.Width(50));

            if (picked != color)
            {
                color = picked;
                hex = ColorToHex(color);
            }

            GUILayout.Label("#", GUILayout.Width(12));
            string newHex = EditorGUILayout.TextField(hex, GUILayout.Width(70));
            if (newHex != hex)
            {
                hex = newHex.Replace("#", "").ToUpper();
                if (TryParseHex(hex, out Color parsed)) color = parsed;
            }
            EditorGUILayout.EndHorizontal();
        }

        private static string ColorToHex(Color c)
        {
            Color32 c32 = c;
            return $"{c32.r:X2}{c32.g:X2}{c32.b:X2}";
        }

        private static bool TryParseHex(string hex, out Color color)
        {
            color = Color.white;
            if (hex.Length != 6) return false;
            try
            {
                byte r = System.Convert.ToByte(hex.Substring(0, 2), 16);
                byte g = System.Convert.ToByte(hex.Substring(2, 2), 16);
                byte b = System.Convert.ToByte(hex.Substring(4, 2), 16);
                color = new Color32(r, g, b, 255);
                return true;
            }
            catch { return false; }
        }

        // ── Preview ───────────────────────────────────────────────────────
        private void PreviewEdges()
        {
            _previewSegments = RunAnalyzer();
            if (_previewSegments == null) return;

            _status = $"Preview: {_previewSegments.Count} segments detected.";
            SceneView.duringSceneGui -= DrawPreviewGizmos;
            SceneView.duringSceneGui += DrawPreviewGizmos;
            SceneView.RepaintAll();
        }

        private void DrawPreviewGizmos(SceneView sv)
        {
            if (_previewSegments == null) return;
            Handles.color = Color.magenta;
            float halfH = _wallHeight * 0.5f;
            foreach (var seg in _previewSegments)
                Handles.DrawLine(seg.StartWorld + Vector3.up * halfH,
                                 seg.EndWorld   + Vector3.up * halfH, 2f);
        }

        // ── Clear ─────────────────────────────────────────────────────────
        private void ClearGenerated()
        {
            SceneView.duringSceneGui -= DrawPreviewGizmos;
            _previewSegments = null;

            GameObject root = GameObject.Find(RootName);
            if (root != null)
            {
                Undo.DestroyObjectImmediate(root);
                _status = $"Cleared '{RootName}'.";
            }
            else
            {
                _status = $"Nothing to clear — '{RootName}' not found.";
            }
            SceneView.RepaintAll();
        }

        // ── Generate (single combined mesh for walls) ─────────────────────
        private void GenerateWalls()
        {
            SceneView.duringSceneGui -= DrawPreviewGizmos;
            _previewSegments = null;

            List<WallSegment> segments = RunAnalyzer();
            if (segments == null) return;

            // Replace existing
            GameObject existingRoot = GameObject.Find(RootName);
            if (existingRoot != null)
                Undo.DestroyObjectImmediate(existingRoot);

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Generate Walls");

            Material wallMat    = MakeMaterial(_wallColor);
            Material floorMat   = MakeMaterial(_floorColor);
            Material ceilingMat = MakeMaterial(_ceilingColor);

            // ── Single combined wall mesh ────────────────────────────────
            if (segments.Count > 0)
            {
                Mesh wallMesh = BuildCombinedWallMesh(segments);

                GameObject wallsGO = new GameObject("Walls", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                Undo.RegisterCreatedObjectUndo(wallsGO, "Generate Walls");
                wallsGO.transform.SetParent(root.transform, true);

                wallsGO.GetComponent<MeshFilter>().sharedMesh   = wallMesh;
                wallsGO.GetComponent<MeshCollider>().sharedMesh = wallMesh;
                wallsGO.GetComponent<MeshRenderer>().sharedMaterial = wallMat;
            }

            // ── Floor & Ceiling (still primitive cubes — each is one mesh) ─
            float planW = KnownPlanWidthMetres;
            float planD = KnownPlanHeightMetres;
            Vector3 planCentre = new Vector3(planW * 0.5f, 0f, planD * 0.5f);

            if (_generateFloor)
            {
                GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Undo.RegisterCreatedObjectUndo(floor, "Generate Walls");
                floor.name = "Floor";
                floor.transform.SetParent(root.transform, true);
                floor.transform.position   = new Vector3(planCentre.x, -_floorThickness * 0.5f, planCentre.z);
                floor.transform.localScale = new Vector3(planW, _floorThickness, planD);
                floor.GetComponent<MeshRenderer>().sharedMaterial = floorMat;
            }

            if (_generateCeiling)
            {
                GameObject ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Undo.RegisterCreatedObjectUndo(ceiling, "Generate Walls");
                ceiling.name = "Ceiling";
                ceiling.transform.SetParent(root.transform, true);
                ceiling.transform.position   = new Vector3(planCentre.x, _wallHeight + _floorThickness * 0.5f, planCentre.z);
                ceiling.transform.localScale = new Vector3(planW, _floorThickness, planD);
                ceiling.GetComponent<MeshRenderer>().sharedMaterial = ceilingMat;
            }

            _status = $"Done — {segments.Count} segments merged into one wall mesh" +
                      (_generateFloor   ? " + floor"   : "") +
                      (_generateCeiling ? " + ceiling" : "") + ".";

            Debug.Log($"[FloorPlanWallGenerator] {segments.Count} segments combined into single mesh.");
        }

        // ── Combined Mesh Builder ─────────────────────────────────────────
        private Mesh BuildCombinedWallMesh(List<WallSegment> segments)
        {
            var verts   = new List<Vector3>();
            var norms   = new List<Vector3>();
            var uvs     = new List<Vector2>();
            var tris    = new List<int>();

            float halfH = _wallHeight * 0.5f;

            foreach (WallSegment seg in segments)
            {
                Vector3 mid = (seg.StartWorld + seg.EndWorld) * 0.5f + Vector3.up * halfH;
                Vector3 size = seg.Orientation == WallOrientation.Horizontal
                    ? new Vector3(seg.LengthMetres, _wallHeight, _wallThickness)
                    : new Vector3(_wallThickness, _wallHeight, seg.LengthMetres);

                AppendBox(verts, norms, uvs, tris, mid, size);
            }

            var mesh = new Mesh
            {
                name = "GeneratedWallsMesh",
                indexFormat = verts.Count > 65000
                    ? UnityEngine.Rendering.IndexFormat.UInt32
                    : UnityEngine.Rendering.IndexFormat.UInt16
            };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        // Appends 24 verts + 36 indices for one axis-aligned box.
        private static void AppendBox(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            Vector3 center, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            int baseIdx = verts.Count;

            // 8 corners
            Vector3 p0 = center + new Vector3(-h.x, -h.y, -h.z);
            Vector3 p1 = center + new Vector3( h.x, -h.y, -h.z);
            Vector3 p2 = center + new Vector3( h.x,  h.y, -h.z);
            Vector3 p3 = center + new Vector3(-h.x,  h.y, -h.z);
            Vector3 p4 = center + new Vector3(-h.x, -h.y,  h.z);
            Vector3 p5 = center + new Vector3( h.x, -h.y,  h.z);
            Vector3 p6 = center + new Vector3( h.x,  h.y,  h.z);
            Vector3 p7 = center + new Vector3(-h.x,  h.y,  h.z);

            // Front face (-Z)
            AddQuad(verts, norms, uvs, tris, p0, p1, p2, p3, Vector3.back,    baseIdx + 0);
            // Back face (+Z)
            AddQuad(verts, norms, uvs, tris, p5, p4, p7, p6, Vector3.forward, baseIdx + 4);
            // Left face (-X)
            AddQuad(verts, norms, uvs, tris, p4, p0, p3, p7, Vector3.left,    baseIdx + 8);
            // Right face (+X)
            AddQuad(verts, norms, uvs, tris, p1, p5, p6, p2, Vector3.right,   baseIdx + 12);
            // Bottom face (-Y)
            AddQuad(verts, norms, uvs, tris, p4, p5, p1, p0, Vector3.down,    baseIdx + 16);
            // Top face (+Y)
            AddQuad(verts, norms, uvs, tris, p3, p2, p6, p7, Vector3.up,      baseIdx + 20);
        }

        private static void AddQuad(
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<int> tris,
            Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, int startIdx)
        {
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            norms.Add(normal); norms.Add(normal); norms.Add(normal); norms.Add(normal);
            uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
            uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));

            // Two triangles (CCW from outside)
            tris.Add(startIdx + 0); tris.Add(startIdx + 2); tris.Add(startIdx + 1);
            tris.Add(startIdx + 0); tris.Add(startIdx + 3); tris.Add(startIdx + 2);
        }

        // ── Helpers ───────────────────────────────────────────────────────
        private List<WallSegment> RunAnalyzer()
        {
            if (_sprite == null) { _status = "No sprite assigned."; return null; }

            Texture2D tex = _sprite.texture;
            if (!tex.isReadable) { _status = "Texture not readable."; return null; }

            float ppm = _overridePPM && _pixelsPerMetre > 0f
                ? _pixelsPerMetre
                : tex.width / KnownPlanWidthMetres;

            _status = "Analyzing…";
            Repaint();

            return FloorPlanTextureAnalyzer.Analyze(tex, ppm, _detectColor, _minWallLength);
        }

        private static Material MakeMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                         ?? Shader.Find("Standard");

            var mat = new Material(shader) { color = color };
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            return mat;
        }

        private static void FixTextureImport(Texture2D tex)
        {
            string path = AssetDatabase.GetAssetPath(tex);
            if (string.IsNullOrEmpty(path)) return;

            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;

            importer.isReadable  = true;
            importer.textureType = TextureImporterType.Sprite;
            EditorUtility.SetDirty(importer);
            importer.SaveAndReimport();
        }

        private void OnDestroy()
        {
            SceneView.duringSceneGui -= DrawPreviewGizmos;
        }
    }
}
