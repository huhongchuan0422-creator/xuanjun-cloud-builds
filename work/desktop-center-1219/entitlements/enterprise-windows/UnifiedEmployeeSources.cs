using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

partial class Workspace {
    // The host owns authorization. This index stores references, never proof of access or consent.
    internal sealed class UnifiedEmployeeSources {
        internal sealed class Scope {
            internal readonly string Owner,Org,Member,Employee,GrantRevision,RoleRevision;
            internal Scope(string owner,string org,string member,string employee,string grantRevision,string roleRevision){
                if(new[]{owner,org,member,employee,grantRevision,roleRevision}.Any(String.IsNullOrWhiteSpace))
                    throw new ArgumentException("岗位资料缺少归属或授权版本。");
                Owner=owner;Org=org;Member=member;Employee=employee;
                GrantRevision=grantRevision;RoleRevision=roleRevision;
            }
        }

        internal sealed class Reference {
            internal readonly string Id,Name;
            internal readonly long Size;
            internal Reference(string id,string name,long size){Id=id;Name=name;Size=size;}
        }

        internal sealed class Snapshot {
            internal readonly string Version;
            internal readonly string Source;
            internal readonly IReadOnlyList<Reference> Files;
            internal readonly bool HasExperience;
            internal Snapshot(string source,string version,Reference[] files,bool hasExperience){
                Source=source;Version=version;Files=Array.AsReadOnly(files);HasExperience=hasExperience;
            }
        }

        sealed class Record {
            public string Id {get;set;}
            public string Path {get;set;}
            public string Hash {get;set;}
            public long Size {get;set;}
        }

        sealed class Index {
            public string Version {get;set;}
            public List<Record> Files {get;set;}
            public string Experience {get;set;}
            internal Snapshot Describe(string source){
                return new Snapshot(source,Version,Files.Select(x=>new Reference(x.Id,Path.GetFileName(x.Path),x.Size)).ToArray(),
                    !String.IsNullOrWhiteSpace(Experience));
            }
        }

        readonly Scope scope;
        readonly Func<Scope,bool> current;
        readonly string path;
        readonly byte[] binding;
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=Int32.MaxValue};

        internal UnifiedEmployeeSources(Scope scope,Func<Scope,bool> current
#if EMPLOYEE_SOURCES_TEST
            ,string testDirectory
#endif
        ){
            if(scope==null||current==null)throw new ArgumentNullException();
            this.scope=scope;this.current=current;
            binding=Encoding.UTF8.GetBytes(json.Serialize(new[]{"Xuanjun/employee-sources/v1",scope.Owner,scope.Org,
                scope.Member,scope.Employee,scope.GrantRevision,scope.RoleRevision}));
#if EMPLOYEE_SOURCES_TEST
            string root=testDirectory;
#else
            string root=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
#endif
            using(var hash=SHA256.Create()){
                path=Path.Combine(root,"XuanjunU1","Workforce",BitConverter.ToString(hash.ComputeHash(binding))+".bin");
            }
        }

        void RequireCurrent(){
            if(!current(scope))throw new UnauthorizedAccessException("岗位或授权已变化，请重新进入。");
        }

        Index Read(Snapshot expected){
            RequireCurrent();
            if(expected!=null&&expected.Source!=path)throw new UnauthorizedAccessException();
            Index data;
            if(!File.Exists(path))data=new Index{Files=new List<Record>()};
            else{
                var bytes=ProtectedData.Unprotect(File.ReadAllBytes(path),binding,DataProtectionScope.CurrentUser);
                try{data=json.Deserialize<Index>(Encoding.UTF8.GetString(bytes));}
                finally{Array.Clear(bytes,0,bytes.Length);}
                if(data==null||data.Files==null||String.IsNullOrEmpty(data.Version))throw new InvalidDataException();
            }
            if(expected!=null&&data.Version!=expected.Version)
                throw new InvalidOperationException("岗位资料已变化，请重新选择。");
            RequireCurrent();
            return data;
        }

        internal Snapshot Load(){return Read(null).Describe(path);}

        internal string ReadExperience(Snapshot expected){
            if(expected==null)throw new ArgumentNullException("expected");
            return Read(expected).Experience??"";
        }

        // Only paths explicitly chosen by the user are opened. Unrelated references remain dormant.
        // null leaves experience unchanged; an explicit empty value clears it.
        internal Snapshot Save(Snapshot expected,IEnumerable<string> chosenPaths,IEnumerable<string> removedIds,
                               string confirmedExperience){
            if(expected==null)throw new ArgumentNullException("expected");
            var index=Read(expected);
            foreach(var id in removedIds)
                if(index.Files.RemoveAll(x=>x.Id==id)!=1)throw new InvalidOperationException("资料已变化。");
            foreach(var file in chosenPaths.Distinct(StringComparer.OrdinalIgnoreCase)){
                RequireCurrent();
                CheckPath(file);
                var bytes=ReadCustomerAttachment(file);
                try{
                    var row=index.Files.SingleOrDefault(x=>String.Equals(x.Path,file,StringComparison.OrdinalIgnoreCase));
                    if(row==null){
                        row=new Record{Id=Guid.NewGuid().ToString("N"),Path=file};
                        index.Files.Add(row);
                    }
                    row.Size=bytes.LongLength;
                    using(var hash=SHA256.Create())row.Hash=Convert.ToBase64String(hash.ComputeHash(bytes));
                }finally{Array.Clear(bytes,0,bytes.Length);}
            }
            if(confirmedExperience!=null)index.Experience=confirmedExperience;
            index.Version=Guid.NewGuid().ToString("N");
            RequireCurrent();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var bytesToSave=Encoding.UTF8.GetBytes(json.Serialize(index));
            string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                var encrypted=ProtectedData.Protect(bytesToSave,binding,DataProtectionScope.CurrentUser);
                using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    stream.Write(encrypted,0,encrypted.Length);stream.Flush(true);
                }
                using(new FileStream(path+".lock",FileMode.OpenOrCreate,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose)){
                    Read(expected);
                    if(File.Exists(path))File.Replace(tmp,path,null);
                    else File.Move(tmp,path);
                }
            }finally{
                Array.Clear(bytesToSave,0,bytesToSave.Length);
                if(File.Exists(tmp))File.Delete(tmp);
            }
            RequireCurrent();
            return index.Describe(path);
        }

        static void CheckPath(string file){
            foreach(var key in new[]{"OneDrive","OneDriveConsumer","OneDriveCommercial"}){
                var root=Environment.GetEnvironmentVariable(key);
                if(!String.IsNullOrEmpty(root)&&file.StartsWith(root.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("请选择同步目录以外的本机资料。");
            }
        }

        // This separate callback is for this model, purpose and turn, not management preview permission.
        internal Selection ReadSelected(Snapshot expected,IEnumerable<string> ids,bool includeExperience,Func<bool> allowed){
            if(expected==null||allowed==null)throw new ArgumentNullException();
            var chosen=ids.ToArray();
            if(chosen.Length==0&&!includeExperience)throw new InvalidOperationException("请先选择本轮资料。");
            if(!allowed())throw new UnauthorizedAccessException();
            var index=Read(expected);
            var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            var paths=new List<string>();
            foreach(var id in chosen){
                var row=index.Files.SingleOrDefault(x=>x.Id==id);
                if(row==null)throw new InvalidOperationException("资料已变化。");
                CheckPath(row.Path);
                files.Add(row.Path,row.Hash);
                paths.Add(row.Path);
            }
            if(includeExperience&&String.IsNullOrWhiteSpace(index.Experience))throw new InvalidOperationException("未选择有效经验。");
            RequireCurrent();
            if(!allowed())throw new UnauthorizedAccessException();
            return new Selection(paths,files,includeExperience?index.Experience:null,()=>{
                if(!allowed())throw new UnauthorizedAccessException();
                Read(expected);
                if(!allowed())throw new UnauthorizedAccessException();
            });
        }

        internal sealed class Selection {
            internal readonly IReadOnlyList<string> Paths;
            internal readonly string Experience;
            readonly Dictionary<string,string> pending;
            Action validate;
            internal Selection(List<string> paths,Dictionary<string,string> files,string experience,Action validate){
                Paths=paths.AsReadOnly();pending=files;Experience=experience;this.validate=validate;
            }
            // Pass to CustomerMediaContent or CustomerNativeTextPayload. The actual encoded bytes must match.
            internal void Observe(string path,string hash){
                string expected;
                if(validate==null||!pending.TryGetValue(path,out expected)||hash!=expected){
                    validate=null;
                    throw new InvalidDataException("本机文件已变化，请重新选择并核对。");
                }
                pending.Remove(path);
            }
            internal void VerifyBeforeSend(){
                var verify=validate;
                validate=null;
                if(verify==null||pending.Count!=0)throw new InvalidOperationException("请重新核对本轮资料。");
                verify();
            }
        }
    }
}
