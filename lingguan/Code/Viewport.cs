using Godot;
public partial class Game
{
    float initialFov;
    const float CourtHeight=14f;

    // Frame the stone and its edge separately from the movement bounds.
    // At end positions the actor retains about ten percent of the screen on
    // either side. The remaining exterior reads as world, not letterbox.
    static Vector3 RoadFrame(Vector3 goal,float aspect)
    {
        float screenHalf=CourtHeight*.5f*Math.Clamp(aspect,.7f,2.65f);
        float maxX=Math.Max(0,CourtHalf.X-screenHalf*.785f);
        return new Vector3(Math.Clamp(goal.X,-maxX,maxX),0,Math.Clamp(goal.Z,-1.22f,1.22f));
    }

    Vector3 RoadView(Vector3 goal)
    {
        if(!FrostRoad)return goal;
        var view=GetViewport().GetVisibleRect().Size;
        return RoadFrame(goal,Math.Max(1,view.X)/Math.Max(1,view.Y));
    }

    void CheckRoadFrame()
    {
        int edges=0;
        foreach(float aspect in new[]{1.25f,16f/9f,2.33f})
        foreach(float x in new[]{-CourtHalf.X,CourtHalf.X})
        foreach(float z in new[]{-CourtHalf.Y,CourtHalf.Y})
        {
            var foot=new Vector3(x,0,z);
            var cameraPoint=RoadFrame(foot,aspect);
            float width=CourtHeight*.5f*aspect;
            float floor=(Math.Abs(cameraPoint.X)+width-CourtHalf.X)/width;
            float deltaH=Math.Abs(foot.X-cameraPoint.X)/width;
            float deltaV=Math.Abs(foot.Z-cameraPoint.Z)*MathF.Sin(Mathf.DegToRad(62f))/(CourtHeight*.5f);
            Demand(deltaH<.796f && deltaV<.60f && floor>.19f && floor<.235f,
                "court safety margin in the camera proof");
            Demand(Limits(foot)==foot,"camera consumes walkable ground");
            edges++;
        }
        GD.Print($"LOOM FRAME aspects=3 edges={edges}");
    }

    void FitCamera()
    {
        var size = GetViewport().GetVisibleRect().Size;
        if (size.Y < 1 || size.X < 1) return;
        // Keep the same visible width on narrower monitors and expose more scenery on wide ones.
        float aspect = size.X / size.Y;
        if(SwordReview){ camera.SetOrthogonal(CourtHeight,.05f,90f);return; }
        float adjust = Mathf.Max(1, 16f / 9 / aspect);
        camera.Fov = Mathf.RadToDeg(2 * Mathf.Atan(Mathf.Tan(Mathf.DegToRad(initialFov * .5f)) * adjust));
    }
}
