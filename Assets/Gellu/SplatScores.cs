using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace Gellu
{
    [Serializable]
    public sealed class SplatEntry
    {
        public string id, initials, date;
        public int seed;
        public float score;
        // Older entries have unsigned photos and still need the text overlay.
        public bool signedCard;

        public static SplatEntry Create(string initials,float score,int seed) => new SplatEntry {
            id=Guid.NewGuid().ToString("N"), initials=initials, score=score, seed=seed,
            date=DateTime.Now.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)
        };
    }

    // One transaction records a run on either or both boards. Its media is
    // shared by ID, so an event can outlive the run's place on All Time.
    public sealed class SplatScores
    {
        [Serializable]
        sealed class Standings
        {
            public string key;
            public List<SplatEntry> entries;
        }

        [Serializable]
        sealed class Archive
        {
            public int version;
            public List<Standings> boards;
        }

        static CultureInfo Invariant => CultureInfo.InvariantCulture;
        static StringComparer Keys => StringComparer.OrdinalIgnoreCase;
        public string Root { get; }
        public string Error { get; private set; }="";
        string Main => Path.Combine(Root,"scores.json");
        string Backup => Path.Combine(Root,"scores.bak");
        string Images => Path.Combine(Root,"images");
        string Image(string id,bool replay) => Path.Combine(Images,id+(replay ? "-replay.png" : ".png"));
        Archive current;
        bool blocked;

        public SplatScores(string root=null)
        {
            Root=root ?? Path.Combine(Application.persistentDataPath,"Gellu","Splats");
            Reload();
        }

        static bool StorageError(Exception ex) => ex is IOException || ex is UnauthorizedAccessException ||
            ex is ArgumentException || ex is InvalidDataException || ex is NotSupportedException;

        // Round through the same one-decimal formatter as the HUD. A sample
        // fraction that players cannot see must never break a displayed tie.
        internal static float Points(float score) => float.Parse(score.ToString("0.0",Invariant),Invariant);
        static bool Valid(SplatEntry e) => e!=null && Guid.TryParseExact(e.id,"N",out _) &&
            !string.IsNullOrEmpty(e.initials) && e.score>0 && !float.IsInfinity(e.score) &&
            DateTime.TryParseExact(e.date,"yyyy-MM-dd",Invariant,DateTimeStyles.None,out _);

        static Archive Load(string path)
        {
            var saved=JsonUtility.FromJson<Archive>(File.ReadAllText(path));
            if(saved==null || saved.version!=1 || saved.boards==null)
                throw new InvalidDataException("Unknown Splat Gallery data.");
            var keys=new HashSet<string>(Keys);
            foreach(var board in saved.boards)
            {
                if(board?.key==null || board.entries==null || !keys.Add(board.key))
                    throw new InvalidDataException("Invalid score board.");
                var ids=new HashSet<string>(Keys);
                float previous=float.PositiveInfinity;
                foreach(var entry in board.entries)
                {
                    if(!Valid(entry) || !ids.Add(entry.id) || Points(entry.score)>previous)
                        throw new InvalidDataException("Invalid splat ranking.");
                    previous=Points(entry.score);
                }
            }
            return saved;
        }

        public void Reload()
        {
            Error="";
            blocked=false;
            foreach(string path in new[]{Main,Backup})
            {
                if(!File.Exists(path)) continue;
                try
                {
                    current=Load(path);
                    if(path==Backup) Error="Recovered splats from the backup.";
                    return;
                }
                catch(Exception ex) when(StorageError(ex)) { Error="Cannot read splats. "+ex.Message; }
            }
            // Never replace an unreadable archive with an empty table.
            blocked=Error!="";
            current=new Archive {version=1,boards=new List<Standings>()};
        }

        static string Key(string value) => value?.Trim() ?? "";

        public IReadOnlyList<SplatEntry> Board(string key)
        {
            key=Key(key);
            foreach(var board in current.boards)
                if(Keys.Equals(board.key,key)) return board.entries;
            return Array.Empty<SplatEntry>();
        }

        public int Rank(string key,float score)
        {
            float points=Points(score);
            int rank=1;
            foreach(var older in Board(key))
            {
                if(Points(older.score)<points) break;
                rank++;
            }
            return rank;
        }

        public byte[] ReadImage(string id,bool replay=false)
        {
            if(!Guid.TryParseExact(id,"N",out _)) return null;
            string path=Image(id,replay);
            try { return File.Exists(path) ? File.ReadAllBytes(path) : null; }
            catch(Exception ex) when(StorageError(ex)) { return null; }
        }

        // Never expose a partial JSON or PNG to the next launch.
        static void Write(string path,byte[] bytes)
        {
            string temp=path+".tmp";
            using(var stream=new FileStream(temp,FileMode.Create,FileAccess.Write,FileShare.None))
            {
                stream.Write(bytes,0,bytes.Length);
                stream.Flush(true);
            }
            if(File.Exists(path)) File.Replace(temp,path,null);
            else File.Move(temp,path);
        }

        static HashSet<string> Ids(Archive archive)
        {
            var ids=new HashSet<string>(Keys);
            foreach(var board in archive.boards)
                foreach(var entry in board.entries) ids.Add(entry.id);
            return ids;
        }

        // Only retire files we know belonged to the displaced backup.
        // An unrelated PNG in the same directory must be left alone.
        HashSet<string> Retiring()
        {
            if(!Directory.Exists(Images) || !File.Exists(Backup)) return null;
            try { return Ids(Load(Backup)); }
            catch(Exception ex) when(StorageError(ex)) { return null; }
        }

        // Stage new lists so a failed write leaves the live ranking intact.
        // Re-encode the known-good state for the backup, even after recovery.
        bool Commit(List<Standings> boards)
        {
            var next=new Archive {version=1,boards=boards};
            var previous=current;
            var retired=Retiring();
            try
            {
                Directory.CreateDirectory(Root);
                if(!File.Exists(Main) && !File.Exists(Backup)) previous=next;
                Write(Backup,Encoding.UTF8.GetBytes(JsonUtility.ToJson(previous)));
                Write(Main,Encoding.UTF8.GetBytes(JsonUtility.ToJson(next)));
            }
            catch(Exception ex) when(StorageError(ex)) { Error="Cannot save splats. "+ex.Message; return false; }
            current=next;
            if(retired==null) return true;
            retired.ExceptWith(Ids(current));
            retired.ExceptWith(Ids(previous));
            try
            {
                foreach(string id in retired)
                {
                    File.Delete(Image(id,false));
                    File.Delete(Image(id,true));
                }
            }
            catch(Exception ex) when(StorageError(ex)) { Error="Saved splats. Could not retire old images. "+ex.Message; }
            return true;
        }

        public bool Submit(SplatEntry entry,string eventKey,int capacity,byte[] image,byte[] replay)
        {
            if(blocked) return false;
            Error="";
            if(!Valid(entry) || capacity<1) { Error="Invalid splat or board size."; return false; }
            if(Ids(current).Contains(entry.id)) return false;
            var boards=new List<Standings>(current.boards);
            bool Insert(string key)
            {
                int index=Rank(key,entry.score)-1;
                if(index>=capacity) return false;
                var rows=new List<SplatEntry>(Board(key));
                rows.Insert(index,entry);
                if(rows.Count>capacity) rows.RemoveRange(capacity,rows.Count-capacity);
                boards.RemoveAll(b=>Keys.Equals(b.key,key));
                boards.Add(new Standings {key=key,entries=rows});
                return true;
            }
            bool placed=Insert("");
            eventKey=Key(eventKey);
            if(eventKey!="") placed|=Insert(eventKey);
            if(!placed) return false;
            try
            {
                if(image?.Length>0 || replay?.Length>0) Directory.CreateDirectory(Images);
                if(image?.Length>0) Write(Image(entry.id,false),image);
                if(replay?.Length>0) Write(Image(entry.id,true),replay);
            }
            catch(Exception ex) when(StorageError(ex)) { Error="Could not save splat artwork. "+ex.Message; }
            return Commit(boards);
        }

        // The score and replay are already on disk by the time the final
        // letter lands. Attach the photo without resubmitting either board.
        internal bool SaveCard(string id,byte[] image)
        {
            if(blocked || image==null || image.Length==0 || !Ids(current).Contains(id)) return false;
            try
            {
                Directory.CreateDirectory(Images);
                Write(Image(id,false),image);
                return true;
            }
            catch(Exception ex) when(StorageError(ex))
            {
                Error="Could not save splat card. "+ex.Message;
                return false;
            }
        }

        public bool Clear(string key)
        {
            if(blocked) return false;
            Error="";
            key=Key(key);
            var boards=new List<Standings>(current.boards);
            return boards.RemoveAll(b=>Keys.Equals(b.key,key))==0 || Commit(boards);
        }

        static string Csv(string value)
        {
            // User-entered text stays literal in spreadsheet applications.
            if(value.Length>0 && "=+-@".IndexOf(value[0])>=0) value="'"+value;
            return "\""+value.Replace("\"","\"\"")+"\"";
        }

        public bool Export(string path,string key)
        {
            if(blocked) return false;
            Error="";
            key=Key(key);
            var csv=new StringBuilder("Board,Rank,Initials,Goop,Date,Seed,ID\r\n");
            int rank=0;
            foreach(var entry in Board(key))
                csv.Append(Csv(key=="" ? "All Time" : key)).Append(',').Append(++rank).Append(',')
                    .Append(Csv(entry.initials)).Append(',').Append(entry.score.ToString("0.0",Invariant))
                    .Append(',').Append(entry.date).Append(',').Append(entry.seed).Append(',').Append(entry.id).Append("\r\n");
            try { Write(path,Encoding.UTF8.GetBytes(csv.ToString())); return true; }
            catch(Exception ex) when(StorageError(ex)) { Error="Cannot export splats. "+ex.Message; return false; }
        }
    }
}
