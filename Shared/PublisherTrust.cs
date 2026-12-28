using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Runtime.InteropServices;

namespace KTouchShared {
 public static class PublisherTrust {
  // Deliberately empty until the owner authorizes a publisher certificate
  // through a reviewed source release. A hash/digest alone never authorizes execution.
  public const string ApprovedPublisherCertificateSha256="";
  public static bool Available{get{return ApprovedPublisherCertificateSha256.Length==64;}}
  static string Digest(byte[] bytes){using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();}
  public static string FileSha(string path){using(var sha=SHA256.Create())using(var st=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(st)).Replace("-","").ToLowerInvariant();}
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct FileInfoTrust {public uint Size;[MarshalAs(UnmanagedType.LPWStr)]public string Path;public IntPtr File;public IntPtr Subject;}
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct TrustData {public uint Size;public IntPtr Callback,SIP;public uint UI,Revocation,Union;public IntPtr File;public uint StateAction;public IntPtr StateData;public IntPtr UrlReference;public uint ProviderFlags,UIContext;public IntPtr SignatureSettings;}
  [DllImport("wintrust.dll",ExactSpelling=true,PreserveSig=true)]static extern int WinVerifyTrust(IntPtr hwnd,ref Guid action,ref TrustData data);
  public static bool Verify(string path){
   if(!Available||!File.Exists(path))return false;
   try{
    using(var signer=new X509Certificate2(X509Certificate.CreateFromSignedFile(path))){if(!string.Equals(Digest(signer.RawData),ApprovedPublisherCertificateSha256,StringComparison.OrdinalIgnoreCase))return false;}
    var info=new FileInfoTrust{Size=(uint)Marshal.SizeOf(typeof(FileInfoTrust)),Path=path};IntPtr ptr=Marshal.AllocHGlobal((int)info.Size);
    try{Marshal.StructureToPtr(info,ptr,false);var action=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");var data=new TrustData{Size=(uint)Marshal.SizeOf(typeof(TrustData)),UI=2,Revocation=1,Union=1,File=ptr,StateAction=1,ProviderFlags=0x80};int result=WinVerifyTrust(new IntPtr(-1),ref action,ref data);data.StateAction=2;WinVerifyTrust(new IntPtr(-1),ref action,ref data);return result==0;}finally{Marshal.DestroyStructure(ptr,typeof(FileInfoTrust));Marshal.FreeHGlobal(ptr);}
   }catch{return false;}
  }
 }
}
