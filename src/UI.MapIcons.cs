using Godot;
using MegaCrit.Sts2.Core.Map;

namespace WhatIf;

internal static partial class UI
{
    private static Texture2D? LoadMapIcon(MapPointType type)
    {
        try
        {
            var path = MapIcons.NativePath(type);
            if (path != null && ResourceLoader.Exists(path) &&
                ResourceLoader.Load<Texture2D>(path) is { } icon) return icon;
        }
        catch (Exception e) { Entry.Error(e); }

        try
        {
            using var image = new Image();
            var svg = $"<svg xmlns='http://www.w3.org/2000/svg' width='96' height='96' viewBox='0 0 32 32'>" +
                $"<path fill='white' fill-rule='evenodd' d='{MapIcons.Shape(type)}'/></svg>";
            if (image.LoadSvgFromString(svg) == Error.Ok) return ImageTexture.CreateFromImage(image);
        }
        catch (Exception e) { Entry.Error(e); }
        return null;
    }

    private static StyleBoxFlat Disc(int size, Color fill, Color edge, int width=2)
    {
        var style = Box(fill,edge,0);
        style.SetBorderWidthAll(width);
        style.SetCornerRadiusAll(size/2);
        style.CornerDetail = 12;
        return style;
    }

    private static Button MapButton(Control plot,ButtonGroup choices,Vector2 center,MapPointType type,
        Texture2D? texture,bool current,Checkpoint? saved,out Label star)
    {
        int d = MapIcons.Diameter(type);
        var tip = Room(type.ToString());
        if (saved != null) tip += T($" · Floor {saved.Meta.Floor}",$" · 第 {saved.Meta.Floor} 层");
        if (current) tip += T(" · Current"," · 当前位置");
        var b = Add(plot,new Button {
            Position=center-Vector2.One*(d/2f), Size=Vector2.One*d,
            PivotOffset=Vector2.One*(d/2f), Disabled=saved==null,
            ToggleMode=true, ButtonGroup=choices, TooltipText=tip,
            MouseDefaultCursorShape=saved==null ? Control.CursorShape.Arrow : Control.CursorShape.PointingHand
        });
        var quiet = new Color("243641");
        var dim = new Color("506574");
        b.AddThemeStyleboxOverride("normal",Disc(d,new Color("1a403e"),Mint));
        b.AddThemeStyleboxOverride("disabled",Disc(d,quiet,new Color("3d535f"),1));
        b.AddThemeStyleboxOverride("hover",Disc(d,new Color("255951"),new Color("c4ffe0")));
        var selected = Disc(d,Mint,new Color("c4ffe0"));
        b.AddThemeStyleboxOverride("pressed",selected);
        b.AddThemeStyleboxOverride("hover_pressed",selected);
        b.AddThemeStyleboxOverride("focus",Disc(d,Colors.Transparent,Colors.White,1));

        // A separate outline keeps the live position visible even when a different target is selected.
        if (current)
        {
            var ring = Add(b,new Panel { Position=-Vector2.One*4,Size=Vector2.One*(d+8),
                MouseFilter=Control.MouseFilterEnum.Ignore });
            ring.AddThemeStyleboxOverride("panel",Disc(d+8,Colors.Transparent,Gold));
        }
        Control glyph;
        if (texture != null)
        {
            int edge = type==MapPointType.Boss ? 42 : 32;
            // Set IgnoreSize first so Godot won't clamp Size to the texture's native dimensions.
            var rect = Add(b,new TextureRect {
                ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,
                Texture=texture, Size=Vector2.One*edge,
                Position=Vector2.One*((d-edge)/2f)
            });
            // Native ink may be black. Use its alpha as a mask so dark and light skins stay legible.
            rect.Material = IconMask();
            glyph = rect;
        }
        else
        {
            var label = LabelOf(b,saved?.Meta.Floor.ToString() ?? "?",16,Colors.White);
            label.Size = Vector2.One*d;
            label.VerticalAlignment = VerticalAlignment.Center;
            glyph = label;
        }
        glyph.MouseFilter = Control.MouseFilterEnum.Ignore;
        glyph.SelfModulate = saved==null ? dim : Mint;
        b.Toggled += pressed => glyph.SelfModulate = pressed ? Ink : Mint;
        if (saved != null)
        {
            b.MouseEntered += () => b.Scale = Vector2.One*1.08f;
            b.MouseExited += () => b.Scale = Vector2.One;
        }
        star = LabelOf(b,"★",17,Gold);
        star.MouseFilter = Control.MouseFilterEnum.Ignore;
        star.AddThemeColorOverride("font_outline_color",Ink);
        star.AddThemeConstantOverride("outline_size",5);
        star.Position = new Vector2(d-9,-10);
        return b;
    }

    private static ShaderMaterial? iconMask;
    private static ShaderMaterial IconMask() => iconMask ??= new ShaderMaterial
    {
        Shader = new Shader { Code = """
            shader_type canvas_item;
            varying vec4 tint;
            void vertex() { tint = COLOR; }
            void fragment() { COLOR = vec4(tint.rgb, tint.a * texture(TEXTURE,UV).a); }
            """ }
    };
}
