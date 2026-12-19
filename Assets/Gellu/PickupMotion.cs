using UnityEngine;

namespace Gellu
{
    // The outgoing gate owns one pickup. Keep its source in the gate frame
    // and its destination on a particular sample of the moving skin.
    public struct PickupCrossing
    {
        int cell;
        Vector2 origin;
        float units, tier;

        public int Capture(Goop skin,Target gate,int cut,bool preview=false)
        {
            this=default;
            int amount=gate.kind==Gate.Pickup ? 17 :
                gate.kind==Gate.Outline || gate.kind==Gate.Echo ? 6 : 0;
            if(amount==0) return 0;
            origin=gate.center;
            if(!skin.TouchingPickup || (amount==6 && (cut>0 || skin.Fit<=.999f)))
            {
                units=-amount;
                return 0;
            }
            units=amount;
            cell=skin.PickupCell;
            tier=skin.Score+amount>100 ? Mathf.Floor(skin.VisiblePaint)+1 : 0;
            if(preview) skin.pickups.Add(cell,units,tier);
            return amount;
        }

        public void Bind(Material field,Goop skin,float elapsed,Vector4 player)
        {
            if(units>0 && elapsed<.45f)
            {
                if(skin.TrySurfacePoint(cell,out var contact,out _))
                {
                    // A grazing catch can be .19 units from the nearest cell.
                    // Start at the blob's exact center, then pull onto that cell.
                    if(elapsed<.045f)
                    {
                        var gap=origin-(Vector2)player;
                        var start=new Vector2(gap.x*player.z+gap.y*player.w,gap.y*player.z-gap.x*player.w);
                        contact=Vector2.Lerp(start,contact,Mathf.SmoothStep(0,1,elapsed/.045f));
                    }
                    field.SetVector("_Intake",new Vector4(contact.x,contact.y,tier,0));
                }
                else units=0;
            }
            field.SetVector("_Crossing",new Vector4(origin.x,origin.y,units,elapsed));
        }
    }

    // Keep the pressure and the wet bead on the receiving cell while the
    // player moves. The score and the amount of paint in the coat live in Goop.
    public sealed class PickupMotion
    {
        const int Capacity=4;
        const float Lifetime=.69f;

        struct Contact
        {
            public int cell;
            public float age, radius, tier;
            public Vector2 axis;
        }

        readonly Contact[] contacts=new Contact[Capacity];
        readonly Vector4[] sites=new Vector4[Capacity], beads=new Vector4[Capacity], waves=new Vector4[Capacity];
        int count;

        public void Reset() => count=0;

        public void Add(int cell,float units,float tier)
        {
            if(cell<0 || units<=0) return;
            // In a burst, keep the newest impacts. The oldest is already
            // transferring into the permanent layer.
            if(count==Capacity)
            {
                System.Array.Copy(contacts,1,contacts,0,Capacity-1);
                count--;
            }
            float angle=cell*2.399963f+tier*1.17f;
            contacts[count++]=new Contact {
                cell=cell, tier=tier,
                radius=.036f+.084f*Mathf.Min(1.65f,Mathf.Sqrt(units/17)),
                axis=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle))
            };
        }

        public void Step(float dt)
        {
            if(dt<=0) return;
            int live=0;
            for(int i=0;i<count;i++)
            {
                var contact=contacts[i];
                contact.age+=dt;
                if(contact.age<Lifetime) contacts[live++]=contact;
            }
            count=live;
        }

        static float Ease(float age,float begin,float end) =>
            Mathf.SmoothStep(0,1,(age-begin)/(end-begin));

        public void Bind(Material field,Goop skin)
        {
            int live=0;
            for(int i=0;i<count;i++)
            {
                var c=contacts[i];
                // A cut can carry the point of contact away. Retire the
                // pulse permanently so regrowth cannot bring it back.
                if(c.cell>=skin.SampleCount || !skin.TrySurfacePoint(c.cell,out var p,out _)) continue;
                float t=c.age, r=c.radius;
                float dent=Ease(t,0,.049f)*(1-Ease(t,.049f,.14f));
                float rise=Ease(t,.033f,.14f)*(1-Ease(t,.14f,.388f));
                float spread=Ease(t,.14f,.31f);
                float bead=r*Ease(t,.03f,.14f)*(1+.28f*spread)*(1-Ease(t,.23f,.44f));
                float pulse=Ease(t,.025f,.135f)*(1-Ease(t,.135f,Lifetime));
                sites[live]=new Vector4(p.x,p.y,r,c.tier);
                beads[live]=new Vector4(c.axis.x,c.axis.y,bead,r*.57f*rise);
                waves[live]=new Vector4(r*.19f*dent,.03f+t*1.16f,r*.070f*pulse,1/(.115f+.17f*t));
                contacts[live++]=c;
            }
            count=live;
            field.SetFloat("_PickupCount",live);
            if(live==0) return;
            field.SetVectorArray("_PickupSites",sites);
            field.SetVectorArray("_PickupBeads",beads);
            field.SetVectorArray("_PickupWaves",waves);
        }
    }
}
