using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace ChaosControl {
    // A API C do SQLite faz parte do Windows 10/11. Textos são vinculados como UTF-16.
    internal sealed class Database : IDisposable {
        const string Lib="winsqlite3.dll";
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)] static extern int sqlite3_open16(string file,out IntPtr db);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_errmsg16(IntPtr db);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)] static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int length,out IntPtr statement,IntPtr tail);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr statement);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr statement);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode)] static extern int sqlite3_bind_text16(IntPtr statement,int i,string value,int length,IntPtr destroy);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_int64(IntPtr statement,int i,long value);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_bind_null(IntPtr statement,int i);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr statement,int i);
        [DllImport(Lib,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_count(IntPtr statement);
        IntPtr db;
        public Database(string file) {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file)));
            try {
                Check(sqlite3_open16(file,out db)); Query("PRAGMA foreign_keys=ON"); Query("PRAGMA busy_timeout=5000");
                Query("CREATE TABLE IF NOT EXISTS settings (id INTEGER PRIMARY KEY CHECK(id=1), version INTEGER NOT NULL, theme TEXT NOT NULL)");
                Query("INSERT OR IGNORE INTO settings VALUES(1,1,'escuro')");
                Query("CREATE TABLE IF NOT EXISTS movements(id TEXT PRIMARY KEY, day TEXT NOT NULL, cents INTEGER NOT NULL CHECK(cents<>0), reason TEXT NOT NULL, note TEXT)");
                Query("CREATE TABLE IF NOT EXISTS pockets(id TEXT PRIMARY KEY, name TEXT NOT NULL, goal INTEGER CHECK(goal>0), color TEXT NOT NULL)");
                Query("CREATE TABLE IF NOT EXISTS transfers(id TEXT PRIMARY KEY, pocket TEXT NOT NULL REFERENCES pockets(id) ON DELETE CASCADE, day TEXT NOT NULL, cents INTEGER NOT NULL CHECK(cents<>0))");
                Query("CREATE TABLE IF NOT EXISTS movement_details(id TEXT PRIMARY KEY REFERENCES movements(id) ON DELETE CASCADE, account TEXT, category TEXT, card TEXT, pending INTEGER NOT NULL)");
                Query("CREATE TABLE IF NOT EXISTS overview_preferences(profile INTEGER PRIMARY KEY CHECK(profile=1), options TEXT NOT NULL)");
                Query("CREATE TABLE IF NOT EXISTS settled_due_dates(id TEXT PRIMARY KEY REFERENCES movements(id) ON DELETE CASCADE, due TEXT NOT NULL)");
                Query("CREATE TABLE IF NOT EXISTS bank_book(profile INTEGER PRIMARY KEY, data TEXT NOT NULL)");
                Query("CREATE TABLE IF NOT EXISTS movement_search(id TEXT PRIMARY KEY REFERENCES movements(id) ON DELETE CASCADE, added TEXT, document TEXT, tags TEXT)");
                Query("CREATE TABLE IF NOT EXISTS reconciled_movements(id TEXT PRIMARY KEY REFERENCES movements(id) ON DELETE CASCADE)");
                Query("CREATE TABLE IF NOT EXISTS floating_button(profile INTEGER PRIMARY KEY, x INTEGER NOT NULL, y INTEGER NOT NULL)");
                Query("CREATE TABLE IF NOT EXISTS investment_links(id TEXT PRIMARY KEY REFERENCES movements(id) ON DELETE CASCADE)");
                Query("CREATE TABLE IF NOT EXISTS cards(name TEXT PRIMARY KEY)");
            } catch { Dispose(); throw; }
        }
        void Check(int rc) { if(rc!=0) throw new IOException("Falha no banco local. "+Marshal.PtrToStringUni(sqlite3_errmsg16(db))); }
        List<string[]> Query(string sql,params object[] args) {
            IntPtr st; Check(sqlite3_prepare16_v2(db,sql,-1,out st,IntPtr.Zero));
            try {
                for(int i=0;i<args.Length;i++) {
                    object a=args[i]; int pos=i+1;
                    if(a==null) Check(sqlite3_bind_null(st,pos));
                    else if(a is string) Check(sqlite3_bind_text16(st,pos,(string)a,-1,new IntPtr(-1)));
                    else Check(sqlite3_bind_int64(st,pos,Convert.ToInt64(a)));
                }
                var result=new List<string[]>(); int rc;
                while((rc=sqlite3_step(st))==100) {
                    var row=new string[sqlite3_column_count(st)];
                    for(int i=0;i<row.Length;i++) row[i]=Marshal.PtrToStringUni(sqlite3_column_text16(st,i));
                    result.Add(row);
                }
                if(rc!=101) Check(rc); return result;
            } finally { sqlite3_finalize(st); }
        }
        public Ledger Read() {
            var s=Ledger.Empty(); var config=Query("SELECT version,theme FROM settings WHERE id=1")[0];
            var preferences=Query("SELECT options FROM overview_preferences WHERE profile=1");
            if(preferences.Count>0)s.Overview=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<OverviewOptions>(preferences[0][0]);
            var bank=Query("SELECT data FROM bank_book WHERE profile=1");
            if(bank.Count>0)s.Bank=new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=64*1024*1024}.Deserialize<BankBook>(bank[0][0]);
            var pos=Query("SELECT x,y FROM floating_button WHERE profile=1");
            if(pos.Count>0){s.ButtonX=int.Parse(pos[0][0]);s.ButtonY=int.Parse(pos[0][1]);}
            s.Version=int.Parse(config[0]); s.Theme=config[1];
            foreach(var r in Query("SELECT m.id,day,cents,reason,note,account,category,card,pending,EXISTS(SELECT 1 FROM investment_links i WHERE i.id=m.id),(SELECT due FROM settled_due_dates s WHERE s.id=m.id),EXISTS(SELECT 1 FROM reconciled_movements r WHERE r.id=m.id),q.added,q.document,q.tags FROM movements m LEFT JOIN movement_search q ON q.id=m.id LEFT JOIN movement_details d ON m.id=d.id ORDER BY m.rowid")) s.Movements.Add(new Movement{Id=r[0],Date=r[1],Cents=long.Parse(r[2]),Reason=r[3],Note=r[4],Account=r[5],Category=r[6],CardName=r[7],Pending=r[8]=="1",Investment=r[9]=="1",OriginalDueDate=r[10],Reconciled=r[11]=="1",Added=r[12],Document=r[13],Tags=r[14]});
            foreach(var row in Query("SELECT name FROM cards ORDER BY rowid")) s.Cards.Add(row[0]);
            foreach(var r in Query("SELECT id,name,goal,color FROM pockets ORDER BY rowid")) s.Pockets.Add(new Pocket{Id=r[0],Name=r[1],Goal=r[2]==null?(long?)null:long.Parse(r[2]),Color=r[3]});
            foreach(var r in Query("SELECT id,pocket,day,cents FROM transfers ORDER BY rowid")) s.Transfers.Add(new Transfer{Id=r[0],PocketId=r[1],Date=r[2],Cents=long.Parse(r[3])});
            s.Validate(); return s;
        }
        // Um commit atômico reúne as quatro coleções, inclusive na restauração de backup.
        public Ledger Change(Func<Ledger,Ledger> edit) {
            Query("BEGIN IMMEDIATE");
            try {
                Ledger s=edit(Read()); s.Validate();
                Query("DELETE FROM transfers"); Query("DELETE FROM pockets"); Query("DELETE FROM movements");
                foreach(var m in s.Movements) Query("INSERT INTO movements VALUES(?,?,?,?,?)",m.Id,m.Date,m.Cents,m.Reason,m.Note);
                Query("INSERT OR REPLACE INTO overview_preferences VALUES(1,?)",new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(s.Overview));
                foreach(var m in s.Movements) if(m.OriginalDueDate!=null) Query("INSERT INTO settled_due_dates VALUES(?,?)",m.Id,m.OriginalDueDate);
                Query("INSERT OR REPLACE INTO bank_book VALUES(1,?)",new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=64*1024*1024}.Serialize(s.Bank));
                foreach(var m in s.Movements) if(m.Added!=null || m.Document!=null || m.Tags!=null) Query("INSERT INTO movement_search VALUES(?,?,?,?)",m.Id,m.Added,m.Document,m.Tags);
                foreach(var m in s.Movements) if(m.Reconciled) Query("INSERT INTO reconciled_movements VALUES(?)",m.Id);
                foreach(var m in s.Movements) if(m.Investment) Query("INSERT INTO investment_links VALUES(?)",m.Id);
                Query("DELETE FROM cards");
                foreach(var card in s.Cards) Query("INSERT INTO cards VALUES(?)",card);
                foreach(var m in s.Movements) Query("INSERT INTO movement_details VALUES(?,?,?,?,?)",m.Id,m.Account,m.Category,m.CardName,m.Pending?1:0);
                foreach(var p in s.Pockets) Query("INSERT INTO pockets VALUES(?,?,?,?)",p.Id,p.Name,p.Goal,p.Color);
                foreach(var t in s.Transfers) Query("INSERT INTO transfers VALUES(?,?,?,?)",t.Id,t.PocketId,t.Date,t.Cents);
                SaveButtonPosition(s.ButtonX,s.ButtonY);
                Query("UPDATE settings SET theme=? WHERE id=1",s.Theme);
                Query("COMMIT"); return s;
            } catch { Query("ROLLBACK"); throw; }
        }
        public void SaveButtonPosition(int x,int y){Query("INSERT OR REPLACE INTO floating_button VALUES(1,?,?)",x,y);}
        public void Dispose() { if(db!=IntPtr.Zero) { sqlite3_close(db); db=IntPtr.Zero; } }
    }
}
