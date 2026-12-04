using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RHK.UIFidelity.Captures
{
    // Characterizes the pinned API. A passing capture does not accept a game screen.
    public sealed class NativeSurfaceApiProbe
    {
        [UnityTest,Category("UIFeatureProbe"),Timeout(90000)]
        public IEnumerator PaperSurfaceRimGradientShadowAndContent()
        {
            var settings=UnityEngine.Object.Instantiate(Resources.Load<PanelSettings>("GamePanelSettings"));
            var target=new RenderTexture(512,320,0,RenderTextureFormat.ARGB32);target.Create();
            settings.targetTexture=target;settings.scaleMode=PanelScaleMode.ConstantPixelSize;settings.scale=1;
            settings.clearColor=true;settings.colorClearValue=Color.white;
            var owner=new GameObject("Paper surface feature probe");owner.SetActive(false);
            var doc=owner.AddComponent<UIDocument>();doc.panelSettings=settings;owner.SetActive(true);
            RHK.UI.Controls.HtmlPaperSurface paint=null;Texture2D pixels=null;
            try
            {
                var paper=new VisualElement();paper.style.position=Position.Absolute;paper.style.left=50;paper.style.top=40;
                paper.style.width=360;paper.style.height=200;paper.style.paddingTop=30;paper.style.paddingLeft=30;
                var label=new Label("UNBLURRED CONTENT");label.style.fontSize=22;label.style.color=Color.black;paper.Add(label);
                doc.rootVisualElement.Add(paper);paint=new RHK.UI.Controls.HtmlPaperSurface(paper);
                yield return null;yield return null;yield return null;yield return null;
                pixels=new Texture2D(512,320,TextureFormat.RGBA32,false);ReadInto(target,pixels);
                var directory=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../outputs/UI-MIGRATION-AUDIT/native-feature-probe"));Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory,"shared-paper.png"),pixels.EncodeToPNG());
                AssertColor(pixels.GetPixel(52,220),new Color32(255,243,218,255),"The source four-pixel inset rim must remain visible.");
                var a=pixels.GetPixel(110,320-150);var b=pixels.GetPixel(380,320-210);
                Assert.That(a.b,Is.GreaterThan(b.b+.03f),"Source diagonal gradient must vary across the panel.");
                var shadow=pixels.GetPixel(230,320-250);
                Assert.That(shadow.r,Is.LessThan(.99f),"Native blur must extend the isolated shadow outside the paper.");
                int textInk=0;for(int y=70;y<105;y++)for(int x=80;x<350;x++)if(pixels.GetPixel(x,320-y).r<.12f)textInk++;
                Assert.That(textInk,Is.GreaterThan(30),"The foreground must remain sharp above the independently blurred shadow.");
                var picked=doc.rootVisualElement.panel.Pick(new Vector2(70,180));
                Assert.That(picked?.name,Is.Not.EqualTo("html-paper-shadow"));Assert.That(picked?.name,Is.Not.EqualTo("html-paper-face"));
                paint.Dispose();paint.Dispose();Assert.That(paper.childCount,Is.EqualTo(1));Assert.That(paper[0],Is.SameAs(label));
            }
            finally
            {
                paint?.Dispose();settings.targetTexture=null;UnityEngine.Object.Destroy(owner);UnityEngine.Object.Destroy(settings);
                if(pixels!=null)UnityEngine.Object.Destroy(pixels);target.Release();UnityEngine.Object.Destroy(target);
            }
        }
        [UnityTest, Category("UIFeatureProbe"), Timeout(90000)]
        public IEnumerator SharedButtonsPreserveTextGradientAndSubmit()
        {
            var settings = UnityEngine.Object.Instantiate(Resources.Load<PanelSettings>("GamePanelSettings"));
            var target = new RenderTexture(512, 200, 0, RenderTextureFormat.ARGB32); target.Create();
            settings.targetTexture=target;settings.scaleMode=PanelScaleMode.ConstantPixelSize;settings.scale=1;
            settings.clearColor=true;settings.colorClearValue=Color.white;
            var owner=new GameObject("Shared button probe");owner.SetActive(false);
            var document=owner.AddComponent<UIDocument>();document.panelSettings=settings;owner.SetActive(true);
            Texture2D pixels=null;Sprite icon=null;RHK.UI.Controls.HtmlButtonSurface primary=null,secondary=null;
            try
            {
                var root=document.rootVisualElement;root.AddToClassList("game-root");
                root.styleSheets.Add(Resources.Load<StyleSheet>("GameScreen"));
                root.styleSheets.Add(Resources.Load<StyleSheet>("GameFidelity"));
                var a=new Button{text="TEST"};a.style.width=220;a.style.height=60;a.style.marginLeft=10;a.style.marginTop=10;
                var b=new Button{text="TEST"};b.style.width=220;b.style.height=60;b.style.marginLeft=10;b.style.marginTop=12;
                root.Add(a);root.Add(b);a.AddToClassList("primary");
                var iconTexture=Resources.Load<Texture2D>("UIReference/LineIcons/gear");Assert.That(iconTexture,Is.Not.Null);
                icon=Sprite.Create(iconTexture,new Rect(0,0,iconTexture.width,iconTexture.height),new Vector2(.5f,.5f));
                b.style.backgroundImage=new StyleBackground(icon);
                primary=new RHK.UI.Controls.HtmlButtonSurface(a,true);
                secondary=new RHK.UI.Controls.HtmlButtonSurface(b,false,icon);
                int clicked=0;a.clicked+=()=>clicked++;
                yield return null;yield return null;yield return null;
                pixels=new Texture2D(512,200,TextureFormat.RGBA32,false);ReadInto(target,pixels);
                var directory=Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath,"../../outputs/UI-MIGRATION-AUDIT/native-feature-probe"));
                Directory.CreateDirectory(directory);File.WriteAllBytes(Path.Combine(directory,"shared-buttons.png"),pixels.EncodeToPNG());
                var top=pixels.GetPixel(210,200-20);var bottom=pixels.GetPixel(210,200-60);
                Assert.That(top.r,Is.GreaterThan(bottom.r+.06f),"Source primary gradient must vary vertically.");
                int lightText=0;
                for(int y=30;y<55;y++)for(int x=70;x<170;x++)
                {var c=pixels.GetPixel(x,200-y);if(c.r>.85f&&c.g>.8f&&c.b>.65f)lightText++;}
                Assert.That(lightText,Is.GreaterThan(15),"The ordinary Button text remains above shared paint.");
                Assert.That(a.childCount,Is.EqualTo(0),"Painting must not alter intrinsic text measurement with children.");
                int iconInk=0;
                for(int y=100;y<125;y++)for(int x=19;x<40;x++)
                {var c=pixels.GetPixel(x,200-y);if(c.r<.5f&&c.g<.4f&&c.b<.3f)iconInk++;}
                Assert.That(iconInk,Is.GreaterThan(8),"Original sprite must remain visible above shared paint.");
                a.Focus();yield return null;yield return null;ReadInto(target,pixels);
                Assert.That(pixels.GetPixel(5,200-35).r,Is.GreaterThan(.95f),"Programmatic focus alone must not invent a keyboard outline.");
                using(var submit=NavigationSubmitEvent.GetPooled())a.SendEvent(submit);
                Assert.That(clicked,Is.EqualTo(1),"Ordinary keyboard submission is preserved.");
                yield return null;yield return null;ReadInto(target,pixels);
                File.WriteAllBytes(Path.Combine(directory,"shared-buttons-keyboard-focus.png"),pixels.EncodeToPNG());
                var focus=pixels.GetPixel(5,200-35);
                Assert.That(focus.g,Is.GreaterThan(focus.r+.15f),"Keyboard focus must retain the source teal outline outside the button.");
                a.SetEnabled(false);using(var submit=NavigationSubmitEvent.GetPooled())a.SendEvent(submit);
                Assert.That(clicked,Is.EqualTo(1),"Disabled button cannot submit.");
                yield return null;yield return null;
                Assert.That(a.resolvedStyle.opacity,Is.EqualTo(.46f).Within(.001f),"Disabled opacity must match the source button rule.");
                primary.Dispose();primary.Dispose();
                Assert.That(a.ClassListContains("html-button-surface"),Is.False);
                secondary.Dispose();Assert.That(b.style.backgroundImage.value.sprite,Is.SameAs(icon));
            }
            finally
            {
                primary?.Dispose();secondary?.Dispose();settings.targetTexture=null;
                UnityEngine.Object.Destroy(owner);UnityEngine.Object.Destroy(settings);
                if(pixels!=null)UnityEngine.Object.Destroy(pixels);target.Release();UnityEngine.Object.Destroy(target);
                if(icon!=null)UnityEngine.Object.Destroy(icon);
            }
        }
        [UnityTest, Category("UIFeatureProbe"), Timeout(90000)]
        public IEnumerator ButtonPaintOrdering()
        {
            var settings = UnityEngine.Object.Instantiate(Resources.Load<PanelSettings>("GamePanelSettings"));
            var target = new RenderTexture(512, 160, 0, RenderTextureFormat.ARGB32); target.Create();
            settings.targetTexture = target; settings.scaleMode = PanelScaleMode.ConstantPixelSize; settings.scale = 1;
            settings.clearColor = true; settings.colorClearValue = Color.white;
            var owner = new GameObject("Button paint ordering probe"); owner.SetActive(false);
            var document = owner.AddComponent<UIDocument>(); document.panelSettings = settings; owner.SetActive(true);
            Texture2D pixels = null;
            try
            {
                var button = new Button { text = "TEST" };
                button.style.width = 220; button.style.height = 100; button.style.fontSize = 32;
                button.style.color = Color.black; button.style.marginLeft = 10; button.style.marginTop = 10;
                var original = button.generateVisualContent;
                button.generateVisualContent = context => {
                    var p = context.painter2D; p.fillColor = Color.yellow;
                    p.BeginPath(); p.MoveTo(Vector2.zero); p.LineTo(new Vector2(220,0));
                    p.LineTo(new Vector2(220,100)); p.LineTo(new Vector2(0,100)); p.ClosePath(); p.Fill();
                };
                button.generateVisualContent += original;
                document.rootVisualElement.Add(button);
                yield return null; yield return null; yield return null;
                pixels = new Texture2D(512, 160, TextureFormat.RGBA32, false); ReadInto(target, pixels);
                var directory = Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, "../../outputs/UI-MIGRATION-AUDIT/native-feature-probe"));
                Directory.CreateDirectory(directory);
                File.WriteAllBytes(Path.Combine(directory, "button-paint-order.png"), pixels.EncodeToPNG());
                int dark = 0;
                for (int y=50;y<110;y++) for (int x=50;x<200;x++)
                { var c=pixels.GetPixel(x,y); if(c.r<.15f&&c.g<.15f&&c.b<.15f) dark++; }
                Assert.That(dark, Is.GreaterThan(30), "Text must remain visible above custom paint.");
                button.generateVisualContent = original;
            }
            finally
            {
                settings.targetTexture = null;
                UnityEngine.Object.Destroy(owner); UnityEngine.Object.Destroy(settings);
                if (pixels != null) UnityEngine.Object.Destroy(pixels);
                target.Release(); UnityEngine.Object.Destroy(target);
            }
        }
        [Serializable] private sealed class Sample
        {
            public string kind;
            public bool saved, normalized, varies;
            public Color left, right, center, top;
        }
        [Serializable] private sealed class Report
        {
            public string unity, graphics, scope = "Native API coordinate/storage characterization; no game UI acceptance";
            public Sample[] samples;
        }
        [Serializable] private sealed class AlphaReport
        {
            public string unity;
            public float colorHelperEndAlpha;
            public string scope = "Explicit-alpha source-background render probe; no game UI acceptance";
        }

        [UnityTest, Category("UIFeatureProbe"), Timeout(90000)]
        public IEnumerator ExplicitAlphaSourceBackgroundAtBothSizes()
        {
            string directory = Path.GetFullPath(Environment.GetEnvironmentVariable("RHK_UI_FEATURE_OUTPUT")
                ?? Path.Combine(UnityEngine.Application.dataPath, "../../outputs/UI-MIGRATION-AUDIT/native-feature-probe"));
            Directory.CreateDirectory(directory);
            var light = new Color32(255, 245, 220, 255);
            var clearLight = new Color32(255, 245, 220, 0);
            var helper = FillGradient.MakeRadialGradient(light, clearLight, Vector2.zero, 100, Vector2.zero, AddressMode.Clamp);
            File.WriteAllText(Path.Combine(directory, "alpha-helper.json"), JsonUtility.ToJson(new AlphaReport {
                unity = UnityEngine.Application.unityVersion, colorHelperEndAlpha = helper.gradient.Evaluate(1).a }, true));
            foreach (var size in new[] { new Vector2Int(1280, 720), new Vector2Int(1920, 1080) })
            {
                int baselineImages = OwnedPaperImages();
                PanelSettings settings = null; GameObject owner = null; RenderTexture target = null;
                Texture2D pixels = null; RHK.UI.Controls.HtmlPaperBackground candidate = null;
                try
                {
                    settings = UnityEngine.Object.Instantiate(Resources.Load<PanelSettings>("GamePanelSettings"));
                    target = new RenderTexture(size.x, size.y, 0, RenderTextureFormat.ARGB32); target.Create();
                    settings.targetTexture = target; settings.scaleMode = PanelScaleMode.ConstantPixelSize;
                    settings.scale = 1; settings.clearColor = true; settings.colorClearValue = Color.black;
                    owner = new GameObject("Owned source gradient alpha probe"); owner.SetActive(false);
                    var document = owner.AddComponent<UIDocument>(); document.panelSettings = settings; owner.SetActive(true);
                    var root = document.rootVisualElement; root.style.width = size.x; root.style.height = size.y;
                    candidate = new RHK.UI.Controls.HtmlPaperBackground(); root.Add(candidate);
                    yield return null; yield return null; yield return null;
                    var previous = RenderTexture.active;
                    try
                    {
                        RenderTexture.active = target; pixels = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
                        pixels.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0); pixels.Apply();
                    }
                    finally { RenderTexture.active = previous; }
                    File.WriteAllBytes(Path.Combine(directory, size.x + "x" + size.y + "-explicit-alpha.png"), pixels.EncodeToPNG());
                    var top = pixels.GetPixel(Mathf.RoundToInt(size.x * .3f), size.y - 2);
                    var bottom = pixels.GetPixel(size.x - 2, 1);
                    Assert.That(top.b, Is.GreaterThan(bottom.b + .04f), "Radial alpha must preserve the base layer below it.");
                    float min = 1, max = 0;
                    for (int y = 2; y < 32; y++) { float b = pixels.GetPixel(size.x - 2, y).b; min = Mathf.Min(min, b); max = Mathf.Max(max, b); }
                    Assert.That(max - min, Is.GreaterThan(3f / 255), "Repeating grain must remain visible outside the radial light.");
                    var corner = pixels.GetPixel(8, 8);
                    var centerBefore = pixels.GetPixel(size.x / 2, size.y / 2);
                    root.style.backgroundColor = Color.magenta;
                    candidate.SetCutout(new Rect(size.x / 4f, size.y / 4f, size.x / 2f, size.y / 2f));
                    yield return null; yield return null; yield return null;
                    ReadInto(target, pixels);
                    File.WriteAllBytes(Path.Combine(directory, size.x + "x" + size.y + "-camera-cutout.png"), pixels.EncodeToPNG());
                    var hole = pixels.GetPixel(size.x / 2, size.y / 2);
                    Assert.That(hole.r, Is.GreaterThan(.99f)); Assert.That(hole.g, Is.LessThan(.01f)); Assert.That(hole.b, Is.GreaterThan(.99f));
                    AssertColor(pixels.GetPixel(8, 8), corner, "Clipping must not shift the background coordinates.");
                    var picked = root.panel.Pick(new Vector2(size.x / 8f, size.y / 8f));
                    Assert.That(picked == null || !candidate.Contains(picked), Is.True, "Decorative background must not intercept input.");
                    candidate.SetCutout(null);
                    yield return null; yield return null;
                    ReadInto(target, pixels);
                    AssertColor(pixels.GetPixel(size.x / 2, size.y / 2), centerBefore, "Removing the camera cutout restores the full background.");
                    candidate.RemoveFromHierarchy();
                    yield return null; yield return null;
                    Assert.That(OwnedPaperImages(), Is.EqualTo(baselineImages), "Detach must release owned paper textures.");
                    root.Add(candidate);
                    yield return null; yield return null; yield return null;
                    ReadInto(target, pixels);
                    AssertColor(pixels.GetPixel(size.x / 2, size.y / 2), centerBefore, "A detached control must render again after attachment.");
                }
                finally
                {
                    if (settings != null) settings.targetTexture = null;
                    candidate?.Dispose();
                    if (owner != null) UnityEngine.Object.Destroy(owner);
                    if (settings != null) UnityEngine.Object.Destroy(settings);
                    if (pixels != null) UnityEngine.Object.Destroy(pixels);
                    if (target != null) { target.Release(); UnityEngine.Object.Destroy(target); }
                }
                yield return null;
                Assert.That(OwnedPaperImages(), Is.EqualTo(baselineImages), "Disposal must release owned paper textures.");
            }
        }

        private static int OwnedPaperImages()
        {
            return Resources.FindObjectsOfTypeAll<Texture2D>().Count(v => v.name.StartsWith("RHK UI paper ", StringComparison.Ordinal));
        }
        private static void AssertColor(Color actual, Color expected, string message)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(2f / 255), message);
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(2f / 255), message);
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(2f / 255), message);
        }
        private static void ReadInto(RenderTexture target, Texture2D pixels)
        {
            var previous = RenderTexture.active;
            try { RenderTexture.active = target; pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0); pixels.Apply(); }
            finally { RenderTexture.active = previous; }
        }

        [UnityTest, Category("UIFeatureProbe"), Timeout(90000)]
        public IEnumerator CoordinateAndStorageControlGrid()
        {
            Assert.That(UnityEngine.Application.unityVersion, Is.EqualTo("6000.3.24f1"));
            string directory = Path.GetFullPath(Environment.GetEnvironmentVariable("RHK_UI_FEATURE_OUTPUT")
                ?? Path.Combine(UnityEngine.Application.dataPath, "../../outputs/UI-MIGRATION-AUDIT/native-feature-probe"));
            Directory.CreateDirectory(directory);
            PanelSettings settings = null;
            GameObject owner = null;
            RenderTexture target = null;
            Texture2D pixels = null;
            var tiles = new List<Tile>();
            try
            {
                var source = Resources.Load<PanelSettings>("GamePanelSettings");
                Assert.That(source, Is.Not.Null);
                settings = UnityEngine.Object.Instantiate(source);
                target = new RenderTexture(512, 256, 0, RenderTextureFormat.ARGB32);
                target.Create();
                settings.targetTexture = target;
                settings.scaleMode = PanelScaleMode.ConstantPixelSize;
                settings.scale = 1;
                settings.clearColor = true;
                settings.colorClearValue = Color.black;
                owner = new GameObject("Owned native UI gradient probe");
                owner.SetActive(false);
                var document = owner.AddComponent<UIDocument>();
                document.panelSettings = settings;
                owner.SetActive(true);
                var root = document.rootVisualElement;
                root.style.width = 512;
                root.style.height = 256;
                for (int row = 0; row < 2; row++)
                for (int column = 0; column < 4; column++)
                {
                    var tile = new Tile(column >= 2, column % 2 == 1, row == 1);
                    tile.style.left = column * 128;
                    tile.style.top = row * 128;
                    root.Add(tile);
                    tiles.Add(tile);
                }
                yield return null;
                yield return null;
                yield return null;
                var previous = RenderTexture.active;
                try
                {
                    RenderTexture.active = target;
                    pixels = new Texture2D(512, 256, TextureFormat.RGBA32, false);
                    pixels.ReadPixels(new Rect(0, 0, 512, 256), 0, 0);
                    pixels.Apply();
                }
                finally { RenderTexture.active = previous; }
                File.WriteAllBytes(Path.Combine(directory, "native-coordinate-storage-grid.png"), pixels.EncodeToPNG());
                var samples = new List<Sample>();
                for (int i = 0; i < tiles.Count; i++)
                {
                    int x = i % 4 * 128, y = i / 4 * 128;
                    var t = tiles[i];
                    var sample = new Sample { kind = t.Radial ? "radial" : "linear", saved = t.Saved, normalized = t.Normalized,
                        left = pixels.GetPixel(x + 8, 255 - y - 64), right = pixels.GetPixel(x + 120, 255 - y - 64),
                        center = pixels.GetPixel(x + 64, 255 - y - 64), top = pixels.GetPixel(x + 64, 255 - y - 8) };
                    sample.varies = Mathf.Abs(t.Radial ? sample.center.r - sample.top.r : sample.left.r - sample.right.r) > .2f;
                    samples.Add(sample);
                }
                File.WriteAllText(Path.Combine(directory, "native-coordinate-storage-grid.json"), JsonUtility.ToJson(new Report {
                    unity = UnityEngine.Application.unityVersion, graphics = SystemInfo.graphicsDeviceType + " / " + SystemInfo.graphicsDeviceName,
                    samples = samples.ToArray() }, true));
                Assert.That(pixels.GetPixel(64, 64).a, Is.GreaterThan(.99f), "Probe geometry must reach the render target.");
            }
            finally
            {
                if (settings != null) settings.targetTexture = null;
                foreach (var tile in tiles) tile.Dispose();
                if (owner != null) UnityEngine.Object.Destroy(owner);
                if (settings != null) UnityEngine.Object.Destroy(settings);
                if (pixels != null) UnityEngine.Object.Destroy(pixels);
                if (target != null) { target.Release(); UnityEngine.Object.Destroy(target); }
            }
            yield return null;
        }

        private sealed class Tile : VisualElement, IDisposable
        {
            public readonly bool Radial, Normalized, Saved;
            private readonly FillGradient fill;
            private VectorImage image;
            public Tile(bool radial, bool normalized, bool saved)
            {
                Radial = radial; Normalized = normalized; Saved = saved;
                style.position = Position.Absolute;
                style.width = 128; style.height = 128;
                pickingMode = PickingMode.Ignore;
                float end = normalized ? 1 : 128;
                var center = Vector2.one * end * .5f;
                fill = radial
                    ? FillGradient.MakeRadialGradient(Color.red, Color.blue, center, end * .5f, center, AddressMode.Clamp)
                    : FillGradient.MakeLinearGradient(Color.red, Color.blue, Vector2.zero, new Vector2(end, 0), AddressMode.Clamp);
                if (saved)
                {
                    image = ScriptableObject.CreateInstance<VectorImage>();
                    using (var painter = new Painter2D())
                    {
                        Paint(painter);
                        Assert.That(painter.SaveToVectorImage(image), Is.True);
                    }
                }
                generateVisualContent += Draw;
            }
            private void Draw(MeshGenerationContext context)
            {
                if (Saved) context.DrawVectorImage(image, Vector2.zero, new Angle(0), Vector2.one);
                else Paint(context.painter2D);
            }
            private void Paint(Painter2D painter)
            {
                painter.fillGradient = fill;
                painter.BeginPath(); painter.MoveTo(Vector2.zero);
                painter.LineTo(new Vector2(128, 0)); painter.LineTo(new Vector2(128, 128));
                painter.LineTo(new Vector2(0, 128)); painter.ClosePath(); painter.Fill();
            }
            public void Dispose()
            {
                generateVisualContent -= Draw;
                if (image != null) UnityEngine.Object.Destroy(image);
                image = null;
            }
        }
    }
}
