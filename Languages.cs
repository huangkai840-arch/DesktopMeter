using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace HardwarePanel
{
    // Translate UI strings at presentation time only. Sensor identifiers, raw readings,
    // saved field numbers and command line switches remain language independent.
    internal static class L
    {
        internal static readonly string[] Codes={"auto","zh-CN","zh-TW","en"};
        internal static readonly string[] Names={"","简体中文","繁體中文","English"};
        static volatile int language=1;
        static readonly Lazy<Dictionary<string,string[]>> translations=new Lazy<Dictionary<string,string[]>>(Load);
        static Dictionary<string,string[]> Load()
        {
            var rows=new Dictionary<string,string[]>(StringComparer.Ordinal);
            using(var r=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("UI.strings"),Encoding.UTF8)){
                string line;
                while((line=r.ReadLine())!=null){
                    if(line.Length==0||line[0]=='#')continue;
                    var words=line.Replace("\\n","\n").Replace("~"," ").Split('|');
                    if(words.Length!=3||Array.Exists(words,string.IsNullOrEmpty))throw new InvalidDataException(line);
                    rows.Add(words[0],words);
                }
            }
            return rows;
        }
        internal static int Resolve(string code,string system)
        {
            int index=Array.IndexOf(Codes,code);
            if(index>0)return index;
            string id=(system??"").ToLowerInvariant();
            if(!id.StartsWith("zh"))return 3;
            return id.Contains("hant")||id.EndsWith("-cht")||id.EndsWith("-tw")||id.EndsWith("-mo")||id.EndsWith("-hk")?2:1;
        }
        internal static void Use(string code){language=Resolve(code,CultureInfo.CurrentUICulture.Name);}
        internal static bool English{get{return language==3;}}
        internal static bool Traditional{get{return language==2;}}
        internal static string Active{get{return Names[language];}}
        internal static string T(string key)
        {
            int id=language;
            if(id==1||string.IsNullOrEmpty(key))return key;
            string[] words;
            return translations.Value.TryGetValue(key,out words)?words[id-1]:key;
        }
        internal static string Alert(string raw)
        {
            if(language==1||string.IsNullOrEmpty(raw))return raw;
            foreach(string key in new[]{"CPU 占用","内存占用","CPU 温度","GPU 温度"})raw=raw.Replace(key,T(key));
            return raw.Replace("（持续 ",T("（持续 ")).Replace(" 秒）",T(" 秒）"));
        }
    }
}
