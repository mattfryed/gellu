using System;
using UnityEngine;

namespace Gellu
{
    // Linear measurements use the same units as the opening clearance.
    [Serializable]
    public sealed class BodyShape
    {
        [Serializable]
        public sealed class Head
        {
            [Range(.15f,.33f)] public float crownRadius=.23f;
            [Range(.145f,.31f)] public float baseRadius=.225f;
            [Tooltip("Distance between the two round ends of the head.")]
            [Range(.19f,.34f)] public float length=.218f;
            [Tooltip("Rise from the chest to the head. A short rise blends the head into the shoulders.")]
            [Range(.22f,.46f)] public float rise=.345f;
        }

        [Serializable]
        public sealed class Torso
        {
            [Tooltip("Draw the waist in from the shoulders to the hips. Negative values shift the fullness down.")]
            [Range(-1,1)] public float taper;
            [Range(.49f,.74f)] public float chestHeight=.65f;
            [Range(.28f,.49f)] public float chestRadius=.377f;
            [Range(.83f,1.21f)] public float length=1.043f;
            [Tooltip("Raise both leg sockets together without moving the shoulders.")]
            [Range(-.08f,.30f)] public float hipLift;
            [Range(.15f,.30f)] public float hipRadius=.217f;
            [Tooltip("Extra depth of the belly below the leg roots. Lower to tuck the underside into the thighs.")]
            [Range(-.06f,.20f)] public float bottomProtrusion;
            [Tooltip("Higher values separate the limbs sooner and sharpen the inside joins.")]
            [Range(0,1)] public float limbCrease=.46f;
            [Tooltip("Shoulder attachment as a fraction of the chest radius.")]
            [Range(.55f,1.08f)] public float shoulderSpread=.343f/.377f;
            [Tooltip("Vertical offset from the chest center.")]
            [Range(-.09f,.08f)] public float shoulderLift=.008f;
            [Tooltip("Leg attachment as a fraction of the hip radius.")]
            [Range(.22f,.85f)] public float legSpread=.101f/.217f;

            internal float Chest => chestRadius*(1+.10f*taper);
            internal float Hip => hipRadius*(1-.24f*taper);
            internal float Height => length-hipLift;
        }

        [Serializable]
        public sealed class Limb
        {
            [Tooltip("Scale both sections together, keeping the joint at the same fraction of the reach. 1 is original length.")]
            [Range(.8f,1.45f)] public float overallLength=1;
            [Tooltip("Degrees of outward bow. Negative angles bring the limb inward.")]
            [Range(-10,24)] public float camber;
            [Tooltip("Increase for a broad root flowing into a narrow wrist or ankle.")]
            [Range(-1,1)] public float taper;
            [Tooltip("Shoulder to elbow, or hip to knee, including half the bend.")]
            [Range(.42f,.68f)] public float upperLength;
            [Tooltip("Elbow to wrist, or knee to ankle, including half the bend.")]
            [Range(.41f,.67f)] public float lowerLength;
            [Tooltip("How far the turn spreads on each side of the elbow or knee. Keeps total reach constant.")]
            [Range(.075f,.235f)] public float bendSoftness=.16f;
            [Range(.085f,.19f)] public float rootRadius;
            [Tooltip("Radius at the elbow or knee.")]
            [Range(.072f,.15f)] public float jointRadius;
            [Tooltip("Radius at the wrist or ankle.")]
            [Range(.055f,.12f)] public float endRadius;
            [Tooltip("Length of the hand or foot past the narrow point.")]
            [Range(.08f,.20f)] public float tipLength;
            [Tooltip("Radius of the rounded hand or foot.")]
            [Range(.06f,.13f)] public float tipRadius;
            [Tooltip("Increase to draw the hand or foot to a finer point. Negative values give it a fuller end.")]
            [Range(-1,1)] public float tipTaper;
            [Tooltip("Extra curl of the hand or foot in degrees. Mirrored across the body.")]
            [Range(-35,35)] public float tipCurl;

            internal float Reach => (upperLength+lowerLength)*overallLength+tipLength+tipRadius;
        }

        public Head head=new Head();
        public Torso torso=new Torso();
        public Limb arms=new Limb {
            upperLength=.57f, lowerLength=.556f, rootRadius=.129f, jointRadius=.094f,
            endRadius=.067f, tipLength=.11f, tipRadius=.076f
        };
        public Limb legs=new Limb {
            upperLength=.545f, lowerLength=.485f, rootRadius=.13f, jointRadius=.105f,
            endRadius=.072f, tipLength=.154f, tipRadius=.086f
        };

        public float PreviewSize(float aspect)
        {
            float height=Mathf.Max(torso.chestHeight+torso.shoulderLift+arms.Reach*Mathf.Lerp(.8f,1,arms.camber/24),
                torso.Height-torso.chestHeight+legs.Reach);
            height=Mathf.Max(height,torso.chestHeight+Mathf.Max(head.rise,torso.Chest-head.baseRadius+.015f)+head.length+head.crownRadius);
            float width=Mathf.Max(torso.Chest*torso.shoulderSpread+arms.Reach,torso.Hip*torso.legSpread+legs.Reach);
            return Mathf.Max(height+.24f,(width+.23f)/aspect);
        }
    }
}
