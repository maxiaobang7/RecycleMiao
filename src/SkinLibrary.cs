using System;
using System.IO;
using System.Collections.Generic;
using System.Text;

namespace RecycleMiao
{
    // Only fixed filenames under one named child of skins/ are read. No commands or external links.
    internal sealed class SkinLibrary
    {
        internal const string Default="default";
        internal readonly string Root;
        readonly string state;
        internal SkinLibrary() : this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"skins"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RecycleMiao","skin-v2.txt")) {}
        internal SkinLibrary(string root,string selected)
        {
            Root=Path.GetFullPath(root);
            state=selected;
        }
        internal static bool ValidName(string name)
        {
            if(String.IsNullOrWhiteSpace(name)||name.Length>64||name!=name.Trim()||name.EndsWith(".")||
                name[0]=='.'||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return false;
            foreach(char c in name)
                if(char.IsControl(c)||char.GetUnicodeCategory(c)==System.Globalization.UnicodeCategory.Format)return false;
            return true;
        }
        static void CheckLocation(string path)
        {
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("皮肤文件和目录必须是本地普通文件或文件夹。");
        }
        internal static Stream Open(string file,int limit)
        {
            CheckLocation(file);
            var data=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read);
            if(data.Length>limit){data.Dispose();throw new InvalidDataException(Path.GetFileName(file)+" 文件太大。");}
            return data;
        }
        internal List<string> Names()
        {
            var list=new List<string>{Default};
            if(Directory.Exists(Root))
            {
                CheckLocation(Root);
                foreach(var dir in Directory.EnumerateDirectories(Root))
                {
                    string n=Path.GetFileName(dir);
                    if(ValidName(n)&&!IsDefault(n))list.Add(n);
                }
            }
            list.Sort(1,list.Count-1,StringComparer.CurrentCultureIgnoreCase);
            return list;
        }
        internal static bool IsDefault(string id){return String.Equals(Default,id,StringComparison.OrdinalIgnoreCase);}
        internal static string Label(string id)
        {
            if(IsDefault(id))return "原版小橘";
            if(id=="Silver")return "银雾";
            if(id=="Tuxedo")return "小奶牛";
            if(id=="Cocoa")return "可可";
            return id;
        }
        internal Atlas Load(string id)
        {
            if(IsDefault(id))return Atlas.Original;
            if(!ValidName(id))throw new InvalidDataException("请填写 skins 下的文件夹名称。");
            string folder=Path.Combine(Root,id);
            if(!Directory.Exists(folder))throw new IOException("找不到这套皮肤，请刷新列表。");
            CheckLocation(Root);CheckLocation(folder);
            bool a=File.Exists(Path.Combine(folder,"mochi.png"));
            bool b=File.Exists(Path.Combine(folder,"stride.png"));
            if(a!=b)throw new InvalidDataException("请同时提供 mochi.png 和 stride.png，缺少 "+(a?"stride.png":"mochi.png")+"。");
            if(a)return Atlas.Create(folder,null);
            string palette=Path.Combine(folder,"skin.json");
            if(!File.Exists(palette))throw new InvalidDataException("缺少 skin.json 或两张完整动作图。");
            using(var file=Open(palette,16384))return Atlas.Create(null,new Coat(file));
        }
        internal void Remember(string id)
        {
            if(!ValidName(id))throw new InvalidDataException();
            Directory.CreateDirectory(Path.GetDirectoryName(state));
            File.WriteAllText(state,id,new UTF8Encoding(false));
        }
        internal Atlas Restore(out string id,out bool failed)
        {
            id=Default;failed=false;
            try
            {
                if(File.Exists(state))
                {
                    string saved;
                    using(var stream=Open(state,512))
                    using(var reader=new StreamReader(stream))saved=reader.ReadToEnd();
                    var atlas=Load(saved);id=saved;return atlas;
                }
            }
            catch{failed=true;}
            return Atlas.Original;
        }
        internal void EnsureFolder()
        {
            Directory.CreateDirectory(Root);
            CheckLocation(Root);
        }
        internal static string Problem(Exception ex)
        {
            if(ex is InvalidDataException)return ex.Message;
            if(ex is UnauthorizedAccessException)return "无法读写该位置，请使用本地可写文件夹。";
            if(ex is IOException)return "文件不存在、被占用或不可读。请检查皮肤目录。";
            return "无法解析皮肤。请检查 PNG 是否完整或 JSON 格式是否正确。";
        }
    }
}
