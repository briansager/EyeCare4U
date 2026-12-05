using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using EyeCare4U.Camera;
using OpenCvSharp;

// Non-camera qualification only: no catalog, capture factory, camera enumeration or capture API is instantiated.
if(args.Length==1 && args[0]=="--native-info") { Console.WriteLine(Cv2.GetBuildInformation()); return; }
var directory=args.Length==2&&args[0]=="--published"?Path.GetFullPath(args[1]):AppContext.BaseDirectory;
if(args.Length!=0 && !(args.Length==2&&args[0]=="--published")) throw new ArgumentException("Use --published <directory> or no arguments.");
if(args.Length>0)
    NativeLibrary.SetDllImportResolver(typeof(Cv2).Assembly,(name,assembly,path)=>name=="OpenCvSharpExtern"?
        NativeLibrary.Load(Path.Combine(directory,"OpenCvSharpExtern.dll")):0);
using var analyzer=new OpenCvFaceAnalyzer(Path.Combine(directory,"Models","haarcascade_frontalface_default.xml"));
using var pattern=new Mat(240,320,MatType.CV_8UC1,Scalar.All(40));
for(var y=0;y<240;y+=20)for(var x=0;x<320;x+=20)
    if(((x+y)/20)%2==0) Cv2.Rectangle(pattern,new Rect(x,y,20,20),Scalar.All(200),-1);
Cv2.ImEncode(".bmp",pattern,out var data);
using var frame=new CameraFrame(data,0,0,TimeSpan.Zero);
for(var i=0;i<3;i++)analyzer.Analyze(frame,false);
using var process=Process.GetCurrentProcess(); var cpu=process.TotalProcessorTime; var watch=Stopwatch.StartNew();
var samples=new List<double>(); var results=new List<string>();
for(var i=0;i<20;i++)
{
    var timer=Stopwatch.StartNew(); var result=analyzer.Analyze(frame,false); timer.Stop();
    samples.Add(timer.Elapsed.TotalMilliseconds); results.Add(result.Observation.ToString());
}
watch.Stop(); process.Refresh(); samples.Sort();
Console.WriteLine(JsonSerializer.Serialize(new { Method="Generated in-memory 320x240 checkerboard; NO CAMERA",Warmup=3,Iterations=20,
    ModelSha256=OpenCvFaceAnalyzer.ModelSha256,OpenCv=Cv2.GetVersionString(),NativeFromPublishedDirectory=args.Length>0,
    ElapsedMilliseconds=watch.Elapsed.TotalMilliseconds,CpuMilliseconds=(process.TotalProcessorTime-cpu).TotalMilliseconds,
    MedianMilliseconds=samples[samples.Count/2],P95Milliseconds=samples[(int)Math.Ceiling(samples.Count*.95)-1],
    PrivateBytes=process.PrivateMemorySize64,WorkingSetBytes=process.WorkingSet64,ManagedBytes=GC.GetTotalMemory(false),
    Results=results.Distinct().ToArray(),Accuracy="Not measured; synthetic operation check only" },new JsonSerializerOptions{WriteIndented=true}));
