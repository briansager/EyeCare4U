using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;

namespace EyeCare4U.Camera;

/// <summary>Lists only moniker property-bag metadata. Never binds a capture filter or starts a stream.</summary>
public sealed class WindowsCameraCatalog : ICameraCatalog
{
    public Task<IReadOnlyList<CameraDevice>> ListAsync(CancellationToken cancellationToken)=>Task.Run<IReadOnlyList<CameraDevice>>(()=>
    {
        var result=new List<CameraDevice>(); object? enumerator=null; IEnumMoniker? monikers=null;
        try
        {
            var type=Type.GetTypeFromCLSID(new("62BE5D10-60EB-11D0-BD3B-00A0C911CE86"),true)!;
            enumerator=Activator.CreateInstance(type)!;
            var category=new Guid("860BB310-5D01-11D0-BD3B-00A0C911CE86");
            var hr=((ICreateDevEnum)enumerator).CreateClassEnumerator(ref category,out monikers,0);
            if(hr==1) return result;
            Marshal.ThrowExceptionForHR(hr);
            if(monikers is null) return result;
            var next=new IMoniker[1];
            while(monikers.Next(1,next,0)==0)
            {
                cancellationToken.ThrowIfCancellationRequested(); object? bag=null;
                try
                {
                    var iid=new Guid("55272A00-42CB-11CE-8135-00AA004BB851");
                    next[0].BindToStorage(null!,null!,ref iid,out bag!);
                    var properties=(IPropertyBag)bag;
                    var id=Read(properties,"DevicePath"); var name=Read(properties,"FriendlyName");
                    if(!string.IsNullOrWhiteSpace(id) && !result.Any(d=>d.Id.Equals(id,StringComparison.OrdinalIgnoreCase)))
                        result.Add(new(id,name??"Unnamed camera"));
                }
                finally { Release(bag); Release(next[0]); }
            }
            return result.Select((device,index)=>result.Count(d=>d.Name==device.Name)>1?
                device with { Name=$"{device.Name} (device {index+1})" }:device).ToArray();
        }
        finally { Release(monikers); Release(enumerator); }
    },cancellationToken);
    private static string? Read(IPropertyBag bag,string key)=>bag.Read(key,out var value,0)==0?value as string:null;
    private static void Release(object? value) { if(value is not null && Marshal.IsComObject(value)) Marshal.FinalReleaseComObject(value); }
    [ComImport,Guid("29840822-5B84-11D0-BD3B-00A0C911CE86"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICreateDevEnum
    {
        [PreserveSig] int CreateClassEnumerator(ref Guid category,[MarshalAs(UnmanagedType.Interface)] out IEnumMoniker? enumerator,int flags);
    }
    [ComImport,Guid("55272A00-42CB-11CE-8135-00AA004BB851"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyBag
    {
        [PreserveSig] int Read([MarshalAs(UnmanagedType.LPWStr)] string name,[MarshalAs(UnmanagedType.Struct)] out object value,nint errorLog);
        [PreserveSig] int Write([MarshalAs(UnmanagedType.LPWStr)] string name,[MarshalAs(UnmanagedType.Struct)] ref object value);
    }
}
