#nullable enable
using System.Runtime.InteropServices;


internal sealed class MfH264Codec : IDisposable {
 readonly int Width,Height,FrameBytes,Duration,Fps,TargetBitrate;
 const int More=unchecked((int)0xc00d6d72), Change=unchecked((int)0xc00d6d61);
 static readonly Guid Major=new("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), Sub=new("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"),
  Size=new("1652c33d-d6b2-4012-b834-72030849a37d"), Rate=new("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"),
  H264Profile=new("ad76a80b-2d5c-4e0b-b375-64e520137036"),
 Bitrate=new("20332624-fb0d-4d9e-bd0d-cbf6786c102e"), Interlace=new("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"),
  Video=Format(0x73646976), H264=Format(0x34363248), Nv12=Format(0x3231564e);
 static Guid Format(uint code)=>new((int)code,0,0x10,0x80,0,0,0xaa,0,0x38,0x9b,0x71);
 [DllImport("mfplat")] static extern int MFStartup(int version,int flags);
 [DllImport("mfplat")] static extern int MFShutdown();
 [DllImport("mfplat")] static extern int MFCreateMediaType(out nint type);
 [DllImport("mfplat")] static extern int MFCreateSample(out nint sample);
 [DllImport("mfplat")] static extern int MFCreateMemoryBuffer(int size,out nint buffer);
 [DllImport("ole32")] static extern int CoCreateInstance(in Guid clsid,nint outer,int context,in Guid iid,out nint item);
 static void Check(int hr,string label){ if(hr<0)throw new Exception($"{label}: 0x{hr:x8}"); }
 static T Call<T>(nint instance,int slot) where T:Delegate => Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(instance),slot*IntPtr.Size));

 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int SetGuidCall(nint o,in Guid key,in Guid val);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int Set32Call(nint o,in Guid key,uint val);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int Set64Call(nint o,in Guid key,ulong val);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int InputCall(nint c,int id,nint s,int flags);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int MessageCall(nint c,int msg,nint parameter);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int LockCall(nint b,out nint ptr,out int max,out int size);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int SimpleCall(nint b);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int SetLengthCall(nint b,int size);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int SetTimeCall(nint s,long time);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int AddBufferCall(nint s,nint b);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int OutputInfoCall(nint c,int id,out Info info);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int OutputCall(nint c,int flags,int count,ref Output output,out int status);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int GetTimeCall(nint s,out long time);
 [UnmanagedFunctionPointer(CallingConvention.StdCall)]
 private delegate int GetObjectCall(nint s,out nint result);

 static void Release(nint x){if(x!=0)Marshal.Release(x);}
 static nint Codec(string id){
  Check(CoCreateInstance(new Guid(id),0,1,new Guid("bf94c121-5b05-4e6f-8000-ba598961414d"),out var c),"CoCreateInstance");
  return c;
 }
 nint Type(Guid kind){
  Check(MFCreateMediaType(out var type),"create type");
  try{
  SetGuid(type,Major,Video);SetGuid(type,Sub,kind);
  U64(type,Size,((ulong)Width<<32)|(uint)Height);U64(type,Rate,((ulong)Fps<<32)|1);
  U32(type,Interlace,2);if(kind==H264){
   U32(type,Bitrate,(uint)TargetBitrate);
   if(!decoder)U32(type,H264Profile,256); // MF H.264 constrained baseline.
  }
  return type;
  }catch{Release(type);throw;}
 }
 static void SetGuid(nint o,Guid key,Guid val)=>Check(Call<SetGuidCall>(o,24)(o,in key,in val),"SetGUID");
 static void U32(nint o,Guid key,uint val)=>Check(Call<Set32Call>(o,21)(o,in key,val),"SetUINT32");
 static void U64(nint o,Guid key,ulong val)=>Check(Call<Set64Call>(o,22)(o,in key,val),"SetUINT64");
 static void Media(nint c,bool input,nint t)=>Check(Call<InputCall>(c,input?15:16)(c,0,t,0),input?"input type":"output type");
 static void Message(nint c,int msg)=>Check(Call<MessageCall>(c,23)(c,msg,0),"message "+msg);
 nint Sample(int size,byte[]? data=null,long time=0){
  Check(MFCreateSample(out var s),"create sample");
  nint b=0;
  try{
   Check(MFCreateMemoryBuffer(size,out b),"create buffer");
   if(data!=null){
    nint ptr;
    Check(Call<LockCall>(b,3)(b,out ptr,out _,out _),"lock");
    try{Marshal.Copy(data,0,ptr,data.Length);}finally{Check(Call<SimpleCall>(b,4)(b),"unlock");}
    Check(Call<SetLengthCall>(b,6)(b,data.Length),"length");
    Check(Call<SetTimeCall>(s,36)(s,time),"time");
    Check(Call<SetTimeCall>(s,38)(s,Duration),"duration");
   }
   Check(Call<AddBufferCall>(s,42)(s,b),"add buffer");
   return s;
  }catch{Release(s);throw;}finally{Release(b);}
 }
 static void Input(nint c,nint s)=>Check(Call<InputCall>(c,24)(c,0,s,0),"ProcessInput");
 [StructLayout(LayoutKind.Sequential)] struct Info {public int flags,size,alignment;}
 [StructLayout(LayoutKind.Sequential)] struct Output {public int stream;public nint sample;public int status;public nint events;}
 void Pull(nint c,List<(byte[] data,long time)> dst,bool decoder){
  while(true){
   Info info;
   Check(Call<OutputInfoCall>(c,7)(c,0,out info),"output info");
   nint provided=(info.flags&0x100)!=0?0:Sample(Math.Max(info.size,FrameBytes));
   var output=new Output{sample=provided};
   int status;
   try{
    int hr=Call<OutputCall>(c,25)(c,0,1,ref output,out status);
    if(hr==More)return;
    if(hr==Change&&decoder){
     var type=Type(Nv12);
     try{Media(c,false,type);}finally{Release(type);}
     continue;
    }
    Check(hr,"ProcessOutput");
    long time;
    Check(Call<GetTimeCall>(output.sample,35)(output.sample,out time),"read time");
    nint buf;
    Check(Call<GetObjectCall>(output.sample,41)(output.sample,out buf),"buffer");
    try{
     nint ptr;int size;
     Check(Call<LockCall>(buf,3)(buf,out ptr,out _,out size),"read lock");
     try{var bytes=new byte[size];Marshal.Copy(ptr,bytes,0,size);dst.Add((bytes,time));}
     finally{Check(Call<SimpleCall>(buf,4)(buf),"read unlock");}
    }finally{Release(buf);}
   }finally{
    Release(output.events);
    if(output.sample!=provided)Release(output.sample);
    Release(provided);
   }
  }
 }
 static void Start(nint c){Message(c,0x10000000);Message(c,0x10000003);}
 void Drain(nint c,List<(byte[] data,long time)> dst,bool decoder){Message(c,0x10000002);Message(c,1);Pull(c,dst,decoder);}

 readonly bool decoder;
 readonly int ownerThread=Environment.CurrentManagedThreadId;
 nint codec;
 bool started,drained;
 long? lastTimestamp;

 // Create and use each instance on the same MTA thread. Each remote peer owns one decoder.
 public MfH264Codec(bool decoder,int width,int height,int fps,int bitrate=300000){
  if(width<16||height<16||width>1920||height>1088||(width&15)!=0||(height&15)!=0)
   throw new ArgumentOutOfRangeException(nameof(width),"Dimensions must be multiples of 16.");
  if(fps<1||fps>60||bitrate<16000||bitrate>20000000)throw new ArgumentOutOfRangeException(nameof(fps));
  this.decoder=decoder;Width=width;Height=height;Fps=fps;TargetBitrate=bitrate;
  if(Thread.CurrentThread.GetApartmentState()==ApartmentState.STA)throw new InvalidOperationException("Codec requires an MTA thread.");
  FrameBytes=checked(width*height*3/2);Duration=10000000/fps;
  Check(MFStartup(0x20070,0),"MFStartup");started=true;
  nint raw=0,coded=0;
  try{
   codec=Codec(decoder?"62ce7e72-4c71-4d20-b15d-452831a87d9d":"6ca50344-051a-4ded-9779-a43305165e35");
   {
    Check(Call<GetObjectCall>(codec,8)(codec,out var attr),"encoder attrs");
    try{U32(attr,new Guid("9c27891a-ed7a-40e1-88e8-b22727a024ee"),1);}finally{Release(attr);}
   }
   raw=Type(Nv12);coded=Type(H264);
   if(decoder){Media(codec,true,coded);Media(codec,false,raw);}
   else{Media(codec,false,coded);Media(codec,true,raw);}
   Start(codec);
  }catch{Dispose();throw;}finally{Release(coded);Release(raw);}
 }

 public IReadOnlyList<(byte[] data,long time)> Push(byte[] data,long time){
  VerifyThread();
  if(drained)throw new InvalidOperationException("Codec has been drained.");
  ArgumentNullException.ThrowIfNull(data);
  if((!decoder&&data.Length!=FrameBytes)||(decoder&&(data.Length<4||data.Length>8*1024*1024)))
   throw new ArgumentException("Unexpected video frame size.",nameof(data));
  if(time<0||lastTimestamp.HasValue&&time<=lastTimestamp.Value)throw new ArgumentOutOfRangeException(nameof(time));
  var output=new List<(byte[] data,long time)>();
  var sample=Sample(data.Length,data,time);
  try{Input(codec,sample);lastTimestamp=time;Pull(codec,output,decoder);}finally{Release(sample);}
  ValidateOutput(output);
  return output;
 }

 public IReadOnlyList<(byte[] data,long time)> Finish(){
  VerifyThread();
  if(drained)return Array.Empty<(byte[],long)>();
  drained=true;
  var output=new List<(byte[] data,long time)>();
  Drain(codec,output,decoder);
  ValidateOutput(output);
  return output;
 }

 void ValidateOutput(List<(byte[] data,long time)> output){
  foreach(var frame in output){
   if(decoder){
    if(frame.data.Length!=FrameBytes)throw new InvalidDataException("Unexpected NV12 buffer size.");
   }else if(frame.data.Length<4||frame.data[0]!=0||frame.data[1]!=0||
         (frame.data[2]!=1&&(frame.data[2]!=0||frame.data[3]!=1))){
    throw new InvalidDataException("Encoder did not return an Annex B access unit.");
   }
  }
 }

 void VerifyThread(){
  ObjectDisposedException.ThrowIf(!started,this);
  if(ownerThread!=Environment.CurrentManagedThreadId)throw new InvalidOperationException("Codec must remain on its owning thread.");
 }

 public void Dispose(){
  if(!started)return;
  VerifyThread();
  started=false;
  Release(codec);codec=0;
  Check(MFShutdown(),"MFShutdown");
 }
}


