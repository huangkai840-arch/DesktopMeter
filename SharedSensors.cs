using System;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace HardwarePanel
{
    internal static class SharedSensors
    {
        // HWiNFO shared memory v2. Use offsets and strides from the producer, not
        // the size of a C# struct. Leave the mapping open only during a snapshot.
        const int Limit=4*1024*1024;
        static int Int(byte[] b,int i){return BitConverter.ToInt32(b,i);}
        static string Field(byte[] b,int i,int max)
        {
            int n=Array.IndexOf(b,(byte)0,i,max);
            return Encoding.Default.GetString(b,i,n<0?max:n-i).Trim();
        }
        internal static bool HwInfo(byte[] b,long now,SensorMap map)
        {
            if(b.Length<44 || Int(b,0)!=0x53695748 || Int(b,4)<1)return false;
            long poll=BitConverter.ToInt64(b,12);
            if(poll<now-15||poll>now+5)return false;
            int so=Int(b,20),ss=Int(b,24),sn=Int(b,28),ro=Int(b,32),rs=Int(b,36),rn=Int(b,40);
            if(so<44||ss<264||ss>4096||sn<=0||sn>4096||ro<(long)so+(long)sn*ss||
               rs<316||rs>4096||rn<=0||rn>16384||(long)ro+(long)rs*rn>b.Length)return false;
            for(int i=0;i<rn;i++)
            {
                int p=ro+i*rs,k=Int(b,p),j=Int(b,p+4);
                if((k!=1&&k!=3&&k!=7)||j<0||j>=sn)continue;
                int g=so+j*ss;
                string group=Field(b,g+8,128);
                bool gpu=Regex.IsMatch(group,@"^GPU\s*(?:\[#\d+\]|:|\d)",RegexOptions.IgnoreCase);
                if(k==7 && !gpu)continue;
                string name=Field(b,p+12,128);
                // The ANSI degree sign can be a lead byte on a DBCS system.
                // Keep the ASCII unit suffix even if the publisher uses another locale.
                string unit=Encoding.ASCII.GetString(b,p+268,16).Split('\0')[0].Trim();
                double x=BitConverter.ToDouble(b,p+284);
                if(k==1)
                {
                    if(unit.EndsWith("F",StringComparison.OrdinalIgnoreCase))x=(x-32)*5/9;
                    else if(!unit.EndsWith("C",StringComparison.OrdinalIgnoreCase)&&Field(b,p+268,16)!="℃")continue;
                }
                if(k==3&&!unit.Equals("RPM",StringComparison.OrdinalIgnoreCase))continue;
                if(k==7&&unit!="%")continue;
                string id=Int(b,g).ToString("X8")+"-"+Int(b,g+4);
                string device=Regex.Replace(group,@"^GPU\s*\[#\d+\]\s*:\s*","",RegexOptions.IgnoreCase);
                map.Add("HWiNFO",(gpu?"gpu:":"hw:")+id,device,Int(b,p+8).ToString("X8"),name,
                    k==1?Metric.Temperature:k==3?Metric.Fan:Metric.Load,x,5);
            }
            return true;
        }
        internal static bool TryShared(SensorMap map,string name=@"Global\HWiNFO_SENS_SM2")
        {
            try
            {
                using(var file=MemoryMappedFile.OpenExisting(name,MemoryMappedFileRights.Read))
                using(var v=file.CreateViewAccessor(0,0,MemoryMappedFileAccess.Read))
                {
                    if(v.Capacity<44||v.Capacity>Limit)return false;
                    var bytes=new byte[(int)v.Capacity];
                    if(v.ReadArray(0,bytes,0,bytes.Length)!=bytes.Length||v.ReadInt64(12)!=BitConverter.ToInt64(bytes,12)||
                        v.ReadInt32(0)!=Int(bytes,0))return false;
                    return HwInfo(bytes,DateTimeOffset.UtcNow.ToUnixTimeSeconds(),map);
                }
            }
            catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
            return false;
        }

        [DataContract]
        sealed class Node
        {
            [DataMember] public string Text {get;set;}
            [DataMember] public string HardwareId {get;set;}
            [DataMember] public string SensorId {get;set;}
            [DataMember] public string Type {get;set;}
            [DataMember] public string RawValue {get;set;}
            [DataMember] public string Value {get;set;}
            [DataMember] public Node[] Children {get;set;}
        }
        internal static void FromLibre(SensorMap map,string source,string group,string device,string id,
            string name,string type,double? raw)
        {
            if(string.IsNullOrEmpty(id)||!id.StartsWith("/")||!raw.HasValue)return;
            if(string.IsNullOrEmpty(group))group=id.Substring(0,Math.Max(0,id.LastIndexOf('/')));
            if(type=="Fan"||type=="Temperature"||type=="Load")
                map.Add(source,group,device,id,name,type=="Fan"?Metric.Fan:type=="Temperature"?Metric.Temperature:Metric.Load,raw);
        }
        static void Visit(Node node,string group,string device,SensorMap map)
        {
            if(node==null)return;
            if(!string.IsNullOrEmpty(node.HardwareId)){group=node.HardwareId;device=node.Text;}
            if(!string.IsNullOrEmpty(node.SensorId))
            {
                double x;
                bool ok=double.TryParse(node.RawValue,NumberStyles.Float,CultureInfo.InvariantCulture,out x);
                if(!ok && node.RawValue==null && !string.IsNullOrEmpty(node.Value))
                {
                    var match=Regex.Match(node.Value.Trim(),@"^(\d+(?:[.,]\d+)?)\s*(°C|°F|RPM|%)$");
                    ok=match.Success && double.TryParse(match.Groups[1].Value.Replace(',','.'),NumberStyles.Float,CultureInfo.InvariantCulture,out x);
                    string unit=match.Groups[2].Value;
                    if(node.Type=="Temperature"&&(unit=="°C"||unit=="°F")){if(unit=="°F")x=(x-32)*5/9;}
                    else if(!(node.Type=="Fan"&&unit=="RPM")&&!(node.Type=="Load"&&unit=="%"))ok=false;
                }
                if(ok)FromLibre(map,"LHM",group,device,node.SensorId,node.Text,node.Type,x);
            }
            if(node.Children!=null)foreach(var child in node.Children)Visit(child,group,device,map);
        }
        internal static void Json(Stream input,SensorMap map)
        {
            var quotas=new XmlDictionaryReaderQuotas{MaxDepth=48,MaxStringContentLength=4096,MaxArrayLength=16384};
            using(var reader=JsonReaderWriterFactory.CreateJsonReader(input,quotas))
            {
                var serializer=new DataContractJsonSerializer(typeof(Node),new DataContractJsonSerializerSettings{MaxItemsInObjectGraph=80000});
                Visit((Node)serializer.ReadObject(reader),"","",map);
            }
        }
        // Only used with an active LibreHardwareMonitor process. Do not send
        // credentials or follow a response to another local or remote endpoint.
        internal static void ReadLocal(SensorMap map,int port=8085)
        {
            var q=(HttpWebRequest)WebRequest.Create("http://127.0.0.1:"+port.ToString(CultureInfo.InvariantCulture)+"/data.json");
            q.AllowAutoRedirect=false;q.Proxy=null;q.UseDefaultCredentials=false;q.KeepAlive=false;
            q.Timeout=800;q.ReadWriteTimeout=800;
            q.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
            using(var response=(HttpWebResponse)q.GetResponse())
            {
                if(response.StatusCode!=HttpStatusCode.OK||response.ContentLength>Limit)return;
                using(var src=response.GetResponseStream())
                using(var ms=new MemoryStream())
                {
                    byte[] buffer=new byte[8192];
                    int n;
                    while((n=src.Read(buffer,0,buffer.Length))>0)
                    {
                        if(ms.Length+n>Limit)return;
                        ms.Write(buffer,0,n);
                    }
                    ms.Position=0;Json(ms,map);
                }
            }
        }
    }
}
