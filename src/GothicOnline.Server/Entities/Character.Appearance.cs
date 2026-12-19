using GothicOnline.Api;

namespace GothicOnline;

public abstract partial class Character
{
    /// <summary>Player name color seen by all players.</summary>
    public ColorRgb NameColor
    {
        get { ColorValue color = Exists(Native.GetPlayerColorValue(Entity)); return ColorRgb.FromRgb(color.R, color.G, color.B); }
        set => Native.SetPlayerColor(Entity, value.R, value.G, value.B);
    }
    public PlayerVisual Visual => ExistsRef(Native.GetPlayerVisual(Entity));
    /// <summary>Sets the body and head models and textures. Pass armor to apply its visual appearance immediately.</summary>
    public void SetVisual(PlayerVisual visual, ItemInstance? armor = null)
    {
        ArgumentNullException.ThrowIfNull(visual);
        Native.SetPlayerVisual(Entity, Validate.Text(visual.BodyModel), visual.BodyTxt, Validate.Text(visual.HeadModel), visual.HeadTxt,
            visual.TeethTxt, visual.SkinColor, armor);
    }
    public float Fatness
    {
        get => Exists(Native.GetPlayerFatness(Entity));
        set { Validate.Finite(value); Native.SetPlayerFatness(Entity, value); }
    }
    public Scale3 Scale
    {
        get => Exists(Native.GetPlayerScale(Entity));
        set { Validate.Finite(value.X); Validate.Finite(value.Y); Validate.Finite(value.Z); Native.SetPlayerScale(Entity, value.X, value.Y, value.Z); }
    }
    /// <summary>Active MDS animation overlays, such as HUMANS_MILITIA.MDS.</summary>
    public IReadOnlyList<MdsName> Overlays => ExistsRef(Native.GetPlayerOverlays(Entity));
    public bool ApplyOverlay(MdsName overlay) => Native.ApplyPlayerOverlay(Entity, overlay);
    public bool RemoveOverlay(MdsName overlay) => Native.RemovePlayerOverlay(Entity, overlay);

    /// <summary>Plays an animation. For NPCs, check the host and action queue first.</summary>
    public void PlayAnimation(AnimationName animation) => Write("playAni", animation.Value);

    public void StopAnimation(AnimationName animation) => Native.StopAni(Entity, animation);
    public void FadeOutAnimation(AnimationName animation) => Native.FadeOutAni(Entity, animation);
    /// <summary>Currently playing animation, or null.</summary>
    public AnimationName? CurrentAnimation => Native.GetPlayerAni(Entity);
    public int CurrentAnimationId => Exists(Native.GetPlayerAniId(Entity));
    public void PlayFaceAnimation(AnimationName animation) => Native.PlayFaceAni(Entity, animation);
    public void StopFaceAnimation(AnimationName animation) => Native.StopFaceAni(Entity, animation);
    public IReadOnlyList<FaceAnimation> FaceAnimations => Native.GetPlayerFaceAnis(Entity);
}
