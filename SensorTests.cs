using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace HardwarePanel
{
    internal static class SensorTests
    {
        static void Assert(bool ok,string message)
        {
            if(!ok)throw new InvalidOperationException("sensor test: "+message);
        }
        static SensorMap Parse(string raw)
        {
            var map=new SensorMap();
            using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(raw.Replace('\'','"'))))SharedSensors.Json(stream,map);
            return map;
        }
        static Sample Example()
        {
            var map=Parse(@"{
              'Text':'Demo','Children':[
                {'HardwareId':'/amdcpu/0','Text':'AMD Ryzen','Children':[
                  {'Text':'Temperatures','Children':[
                  {'Text':'CPU CCD1 (Tdie)','SensorId':'/amdcpu/0/temperature/2','RawValue':71.5,'Type':'Temperature'},
                  {'Text':'Core (Tctl/Tdie)','SensorId':'/amdcpu/0/temperature/0','Value':'135.5 °F','RawValue':57.5,'Type':'Temperature'}]}]},
                {'Text':'Mainboard','HardwareId':'/motherboard','Children':[
                  {'Text':'Super I/O','HardwareId':'/lpc/nct/0','Children':[
                    {'Text':'CPU Fan','Type':'Control','SensorId':'/lpc/nct/0/control/1','RawValue':37},
                    {'Text':'Chassis Fan #2','Type':'Fan','SensorId':'/lpc/nct/0/fan/1','RawValue':954},
                    {'Text':'CPU Fan #1','Type':'Fan','SensorId':'/lpc/nct/0/fan/0','RawValue':1360}]}]},
                {'Text':'Intel UHD','HardwareId':'/gpu-intel/0','Children':[
                  {'Text':'GPU Core','Type':'Temperature','SensorId':'/gpu-intel/0/temperature/0','RawValue':36},
                  {'Text':'GPU Core','Type':'Load','SensorId':'/gpu-intel/0/load/0','RawValue':5}]},
                {'Text':'AMD Radeon RX 7800 XT','HardwareId':'/gpu-amd/0','Children':[
                  {'Text':'GPU Core','Type':'Temperature','SensorId':'/gpu-amd/0/temperature/0','RawValue':46},
                  {'Text':'GPU Hot Spot','Type':'Temperature','SensorId':'/gpu-amd/0/temperature/1','RawValue':76},
                  {'Text':'GPU Core','Type':'Load','SensorId':'/gpu-amd/0/load/0','RawValue':32},
                  {'Text':'GPU Fan','Type':'Fan','SensorId':'/gpu-amd/0/fan/0','RawValue':1120}]}]}");
            map.Board="MSI  MAG B650 TOMAHAWK WIFI";
            var s=new Sample();
            map.Resolve(s,null);
            return s;
        }
        static void Write(byte[] b,int i,int value){BitConverter.GetBytes(value).CopyTo(b,i);}
        static void Write(byte[] b,int i,string value){Encoding.ASCII.GetBytes(value).CopyTo(b,i);}
        static byte[] Fixture()
        {
            var b=new byte[48+264+2*460];
            Write(b,0,0x53695748);Write(b,4,2);Write(b,12,2000);
            Write(b,20,48);Write(b,24,264);Write(b,28,1);Write(b,32,312);Write(b,36,460);Write(b,40,2);
            Write(b,48,91);Write(b,56,"ASUS EC");
            int r=312;
            Write(b,r,1);Write(b,r+8,23);Write(b,r+12,"CPU Package");b[r+268]=0xb0;Write(b,r+269,"F");
            BitConverter.GetBytes(140.0).CopyTo(b,r+284);
            r+=460;
            Write(b,r,3);Write(b,r+8,27);Write(b,r+12,"CPU_FAN");Write(b,r+268,"RPM");
            BitConverter.GetBytes(1240.0).CopyTo(b,r+284);
            return b;
        }
        internal static void Check()
        {
            var s=Example();
            Assert(s.CpuTemp==57.5&&s.GpuTemp==46&&s.CpuRpm==1360&&s.GpuRpm==1120&&s.GpuLoad==32&&
                s.Card=="AMD Radeon RX 7800 XT","LHM JSON, AMD package and discrete GPU");
            var m=Parse(@"{'Children':[{'Text':'CPU Package','Type':'Temperature','Value':'54,5 °C','SensorId':'/intelcpu/0/temperature/0'},
                {'Text':'CPU Fan','Type':'Fan','Value':'88 %','SensorId':'/lpc/0/fan/1'},
                {'Text':'System Fan','Type':'Fan','Value':'1478 RPM','SensorId':'/lpc/0/fan/2'}]}");
            var fallback=new Sample();m.Resolve(fallback,null);
            Assert(fallback.CpuTemp==54.5&&fallback.CpuRpm==null,"localized fallback, no percent or chassis fan substitution");
            var p=new Preferences("test-sensors.ini");
            var fan=m.Items.Single(r=>r.Kind==Metric.Fan);
            p.SensorKeys[1]=fan.Key;p.Save();
            var saved=new Preferences("test-sensors.ini");saved.Read();m.Resolve(fallback,saved);
            Assert(fallback.CpuRpm==1478&&saved.SensorKeys[1]==fan.Key,"manual fan mapping");
            var offline=new SensorMap();offline.Add("Other","a","b","0","CPU Fan",Metric.Fan,820);
            offline.Resolve(fallback,saved);Assert(fallback.CpuRpm==null,"no substitute after manual source disappears");
            offline.Resolve(fallback,null);Assert(fallback.CpuRpm==820,"restore auto");
            s=Example();
            s.CpuTemp=43;s.CpuRpm=1675;s.GpuTemp=39;s.GpuRpm=1275;s.NvidiaFan=1600;s.GpuStatus="NVIDIA NVML";s.Card="GeForce RTX";
            s.Sensors.NativeReadings(s);s.Sensors.Resolve(s,null);
            Assert(s.CpuTemp==43&&s.CpuRpm==1675&&s.GpuTemp==39&&s.GpuRpm==1275,"validated native paths win");
            var nv=new Sample{NvidiaFan=1630,GpuStatus="NVIDIA NVML"};
            m=new SensorMap();m.NativeReadings(nv);m.Resolve(nv,null);Assert(nv.GpuRpm==1630,"native NVML RPM");
            var data=Fixture();m=new SensorMap();s=new Sample();
            Assert(SharedSensors.HwInfo(data,2005,m),"shared memory v2");
            m.Resolve(s,null);Assert(s.CpuTemp==60 && s.CpuRpm==1240,"HWiNFO RPM and Fahrenheit");
            Assert(!SharedSensors.HwInfo(data,2040,m),"stale sample");
            Write(data,32,int.MaxValue);Assert(!SharedSensors.HwInfo(data,2000,m),"invalid section");
            data=Fixture();Write(data,0,0);Assert(!SharedSensors.HwInfo(data,2000,m),"closed producer");
            Assert(!SharedSensors.HwInfo(new byte[12],2000,m),"short header");
            Assert(SensorSources.Manufacturer("Hewlett-Packard")=="HP"&&SensorSources.Manufacturer("Dell Inc.")=="Dell"&&
                SensorSources.Manufacturer("LENOVO")=="Lenovo"&&SensorSources.Manufacturer("other")=="","OEM routing");
            m=new SensorMap();
            SensorSources.NumericSensor(m,"HP","CPU Temperature","0",523,2,-1);
            SensorSources.NumericSensor(m,"Dell","Processor Fan","1",1550,19,0);
            SensorSources.NumericSensor(m,"Dell","GPU Fan","2",6,5,0);
            SensorSources.NumericSensor(m,"Dell","GPU Fan","3",65535,19,0);
            SensorSources.NumericSensor(m,"HP","GPU Temperature","4",null,2,0);
            m.Resolve(s,null);
            Assert(Math.Abs(s.CpuTemp.Value-52.3)<0.001&&s.CpuRpm==1550&&s.GpuRpm==null&&s.GpuTemp==null,"OEM units, range and nulls");
            m=new SensorMap();m.Add("Lenovo WMI","gamezone","","t","CPU 温度",Metric.Temperature,62);
            m.Add("Lenovo WMI","lenovo","","f","Fan 0",Metric.Fan,1820);
            m.Resolve(s,null);Assert(s.CpuTemp==62&&s.CpuRpm==null,"do not guess fan ID");
            foreach(string brand in new[]{"ASUS","MSI","GIGABYTE","ASRock"})
            {
                m=new SensorMap{Board=brand};
                SharedSensors.FromLibre(m,"OHM","/intelcpu/0","Intel Core","/intelcpu/0/temperature/1","CPU Package","Temperature",52);
                SharedSensors.FromLibre(m,"OHM","/lpc/0",brand,"/lpc/0/fan/3","CPU Fan","Fan",1400);
                SharedSensors.FromLibre(m,"OHM","/gpu-intel/0","Intel Arc","/gpu-intel/0/temperature/0","GPU Core","Temperature",45);
                m.Resolve(s,null);Assert(s.CpuRpm==1400&&s.CpuTemp==52&&s.GpuTemp==45,"generic WMI "+brand);
            }
            Console.WriteLine("PASS sensor selection, manual override, OEM units, NVML priority, LHM JSON, WMI mapping, HWiNFO layout and invalid inputs");
        }
        internal static void Render(Sample s,string filename)
        {
            int page=-1,selected=-1;string key=null;
            var ui=new SensorPanel(new Preferences(null),i=>page=i,(i,k)=>{selected=i;key=k;},delegate{});
            var panel=ui.Build(s,s.Sensors.Board);
            panel.Measure(new Size(panel.Width,1000));
            panel.Height=Math.Ceiling(panel.DesiredSize.Height);Tests.Save(panel,filename);
            var buttons=((StackPanel)panel.Child).Children.OfType<Button>().ToArray();
            Assert(buttons.Length==4,"sensor menu");
            buttons[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(page==1,"fan chooser");
            var list=ui.Build(s,s.Sensors.Board,1);
            var choices=((StackPanel)list.Child).Children.OfType<Button>().ToArray();
            if(choices.Length>1)
            {
                choices[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Assert(selected==1&&!string.IsNullOrEmpty(key)&&page==-1,"click manual entry");
            }
            choices[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(selected==1&&key==null,"reset");
        }
        internal static void Preview()
        {
            TestConnections();
            Render(Example(),"sensors-demo");
            Console.WriteLine("PASS panel rendering and fan selection");
        }
        // Synthetic data published to a private mapping and an ephemeral loopback
        // listener. No test attaches to an actual vendor driver or public port.
        static void TestConnections()
        {
            string name=@"Local\DesktopMeter.Test."+Guid.NewGuid().ToString("N");
            byte[] data=Fixture();
            BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeSeconds()).CopyTo(data,12);
            using(var mm=MemoryMappedFile.CreateNew(name,data.Length))
            using(var v=mm.CreateViewAccessor())
            {
                v.WriteArray(0,data,0,data.Length);
                var m=new SensorMap();
                Assert(SharedSensors.TryShared(m,name)&&m.Items.Count==2,"read private memory mapping");
                v.Write(0,0);
                Assert(!SharedSensors.TryShared(new SensorMap(),name),"stop publishing");
            }
            Assert(!SharedSensors.TryShared(new SensorMap(),name),"producer exited");
            var socket=new TcpListener(IPAddress.Loopback,0);
            socket.Start();
            Exception failure=null;
            var responder=new Thread(new ThreadStart(delegate{
                try
                {
                    using(var client=socket.AcceptTcpClient())
                    using(var io=client.GetStream())
                    using(var reader=new StreamReader(io,Encoding.ASCII))
                    {
                        io.ReadTimeout=2300;
                        Assert(reader.ReadLine().StartsWith("GET /data.json "),"local HTTP path");
                        string line;
                        while(!string.IsNullOrEmpty(line=reader.ReadLine()))
                            Assert(!line.StartsWith("Authorization",StringComparison.OrdinalIgnoreCase),"no credentials");
                        string body=@"{""Text"":""CPU Package"",""SensorId"":""/intelcpu/0/temperature/1"",""RawValue"":66.0,""Type"":""Temperature""}";
                        var bytes=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: "+
                            body.Length+"\r\nConnection: close\r\n\r\n"+body);
                        io.Write(bytes,0,bytes.Length);
                    }
                }catch(Exception e){failure=e;}
            })){IsBackground=true};
            try
            {
                responder.Start();
                var m=new SensorMap();
                SharedSensors.ReadLocal(m,((IPEndPoint)socket.LocalEndpoint).Port);
                Assert(responder.Join(3200)&&failure==null,"local HTTP response");
                var sample=new Sample();m.Resolve(sample,null);
                Assert(sample.CpuTemp==66,"local HTTP sensor selection");
            }
            finally{socket.Stop();}
            Console.WriteLine("PASS loopback JSON and private memory mapping, including provider exit");
        }
    }
}
