using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Gellu
{
    // Capture the live wall pass before the HUD. Both lenses project the XZ
    // quad at unit scale on impact, so this also works with a tall Game view.
    public sealed class SplatCapture : IDisposable
    {
        public const int CardWidth=1280, CardHeight=720;
        internal const int Columns=6, Frames=Columns*Columns;
        const float Interval=.60f/(Frames-1);
        readonly bool replay;
        int next;
        RenderTexture sheet;
        Task<byte[]> imagePng,replayPng;
        bool stopped;

        public SplatCapture(bool replay) => this.replay=replay;
        public byte[] Image => Resolve(imagePng);
        public byte[] Replay => Resolve(replayPng);

        static byte[] Resolve(Task<byte[]> work)
        {
            try { return work?.GetAwaiter().GetResult(); }
            catch(Exception ex)
            {
                Debug.LogWarning("Could not encode the splat image. "+ex.Message);
                return null;
            }
        }

        public void SampleReplay(Camera camera,Transform surface,Material field,float elapsed)
        {
            if(stopped || !replay || next>=Frames || elapsed<next*Interval) return;
            try
            {
                // Keep the entire RGBA sheet below a 16 MiB GPU upload.
                if(!sheet) sheet=Target(448*Columns,252*Columns);
                // A slow frame may span two slots. Keep the playback clock
                // aligned with the impact even on a low frame rate cabinet.
                while(next<Frames && elapsed>=next*Interval)
                {
                    Draw(camera,surface,field,sheet,next);
                    next++;
                }
                if(next==Frames) replayPng=Encode(sheet);
            }
            catch(Exception ex)
            {
                next=Frames;
                Debug.LogWarning("Could not record the impact replay. "+ex.Message);
            }
            finally
            {
                if(next==Frames) ReleaseSheet();
            }
        }

        public void Photograph(Camera camera,Transform surface,Material field)
        {
            if(stopped) return;
            stopped=true;
            try
            {
                var still=Target(CardWidth,CardHeight);
                try
                {
                    Draw(camera,surface,field,still,-1);
                    imagePng=Encode(still);
                }
                finally { RenderTexture.ReleaseTemporary(still); }
            }
            catch(Exception ex)
            {
                Debug.LogWarning("Could not photograph the final splat. "+ex.Message);
            }
        }

        static RenderTexture Target(int width,int height) =>
            RenderTexture.GetTemporary(width,height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);

        static void Draw(Camera camera,Transform surface,Material field,RenderTexture target,int tile)
        {
            const float aspect=16f/9;
            float h=FlightCamera.HalfHeight(aspect),w=h*aspect;
            var projection=Matrix4x4.Ortho(-w,w,-h,h,.01f,100);
            // Draw directly into one tile. Frame zero is at the top left.
            if(tile>=0)
            {
                projection.m00/=Columns;
                projection.m11/=Columns;
                projection.m03=(2*(tile%Columns)+1f)/Columns-1;
                projection.m13=1-(2*(tile/Columns)+1f)/Columns;
            }
            var matrix=Matrix4x4.TRS(surface.position,surface.rotation,new Vector3(w*2,h*2,1));
            var previous=RenderTexture.active;
            bool srgb=GL.sRGBWrite;
            GL.PushMatrix();
            try
            {
                RenderTexture.active=target;
                GL.sRGBWrite=target.sRGB;
                GL.modelview=camera.worldToCameraMatrix;
                GL.LoadProjectionMatrix(projection);
                if(!field.SetPass(0)) throw new InvalidOperationException("Field material unavailable.");
                Graphics.DrawMeshNow(surface.GetComponent<MeshFilter>().sharedMesh,matrix);
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active=previous;
                GL.sRGBWrite=srgb;
            }
        }

        // Encode the replay during name entry and the card during the final
        // hold on the signed wall. Only the owned pixel copy goes off-thread.
        static Task<byte[]> Encode(RenderTexture source)
        {
            int w=source.width,h=source.height;
            var previous=RenderTexture.active;
            var pixels=new Texture2D(w,h,TextureFormat.RGBA32,false,false);
            try
            {
                RenderTexture.active=source;
                pixels.ReadPixels(new Rect(0,0,w,h),0,0,false);
                var bytes=pixels.GetRawTextureData();
                var format=pixels.graphicsFormat;
                return Task.Run(()=>ImageConversion.EncodeArrayToPNG(bytes,format,(uint)w,(uint)h));
            }
            finally
            {
                RenderTexture.active=previous;
                if(Application.isPlaying) UnityEngine.Object.Destroy(pixels);
                else UnityEngine.Object.DestroyImmediate(pixels);
            }
        }

        void ReleaseSheet()
        {
            if(sheet) RenderTexture.ReleaseTemporary(sheet);
            sheet=null;
        }

        public void Dispose()
        {
            stopped=true;
            ReleaseSheet();
        }
    }
}
