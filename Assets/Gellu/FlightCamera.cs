using UnityEngine;

namespace Gellu
{
    [System.Serializable]
    public sealed class FlightCamera
    {
        [Tooltip("Project the course and loose paint in depth. Turn off for the original orthographic view.")]
        public bool perspective=true;
        [Tooltip("Vertical angle in degrees. Gellu keeps the same size at the impact plane.")]
        [Range(25,70)] public float fieldOfView=40;
        [InspectorName("Plane Spacing")]
        [Tooltip("Distance between successive openings. Higher values make distant gates smaller.")]
        [Range(.4f,2)] public float tunnelDepth=1;
        [Tooltip("Maximum tilt of the planes during turns and sideways movement.")]
        [Range(0,8)] public float bankDegrees=3;
        [Tooltip("How much the planes shift as the camera follows Gellu.")]
        [Range(0,1.5f)] public float parallax=.65f;
        [Tooltip("How far detached paint travels towards the camera.")]
        [Range(0,2)] public float dropletDepth=1;

        // A game view can briefly have zero width during a resize.
        static float Aspect(float aspect) => aspect>0 ? Mathf.Max(.05f,aspect) : 16f/9;
        public static float HalfHeight(float aspect) => Mathf.Max(4.6f,7.6f/Aspect(aspect));
        float Fov => Mathf.Clamp(fieldOfView,25,70);
        public float Distance(float halfHeight) => halfHeight/Mathf.Tan(.5f*Fov*Mathf.Deg2Rad);

        internal float GateSpacing => 13*tunnelDepth;

        // Depth is measured in signed gate intervals. Cull planes before
        // they reach the eye. At contact the scale is one for every lens.
        public float Scale(float halfHeight,float depth)
        {
            float d=Distance(halfHeight);
            return d/(d+GateSpacing*depth);
        }

        public void Apply(Camera camera,Transform surface,float halfHeight,bool hybrid)
        {
            if(camera.orthographic==hybrid) camera.orthographic=!hybrid;
            if(hybrid && camera.fieldOfView!=Fov) camera.fieldOfView=Fov;
            if(camera.orthographicSize!=halfHeight) camera.orthographicSize=halfHeight;

            // Dolly along the optical axis only. Bank and follow are applied
            // to the scenery so the camera never skews the cutting plane.
            var eye=Vector3.up*(hybrid ? Distance(halfHeight) : 10);
            var size=new Vector3(2*halfHeight*Aspect(camera.aspect),2*halfHeight,1);
            if(camera.transform.position!=eye) camera.transform.position=eye;
            if(surface.localScale!=size) surface.localScale=size;
        }
    }

    public sealed class FlightMotion
    {
        Vector3 pose, velocity;
        public Vector2 Offset => new Vector2(pose.x,pose.y);
        public float Bank => pose.z;

        public void Reset() => pose=velocity=default;

        public void Step(float dt,Vector2 position,Vector2 movement,Vector2 bend)
        {
            if(dt<=0) return;
            var travel=Vector2.ClampMagnitude(movement/(8*dt),1);
            var midpoint=position-movement*.5f;
            var offset=Vector2.ClampMagnitude(.18f*midpoint+.32f*travel+.23f*bend,1.5f);
            float bank=Mathf.Clamp(.62f*travel.x+.30f*bend.x,-1,1);
            var target=new Vector3(offset.x,offset.y,bank);
            // Exact critically damped spring step for this frame's target.
            const float rate=11;
            var delta=pose-target;
            var v=velocity+rate*delta;
            float decay=Mathf.Exp(-rate*dt);
            pose=target+(delta+v*dt)*decay;
            velocity=(velocity-rate*dt*v)*decay;
        }
    }
}
