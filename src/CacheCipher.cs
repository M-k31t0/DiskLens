using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace DiskLens {
    // .NET Framework 4.8 has no AesGcm class. Use the Windows CNG provider.
    // Each snapshot gets an independent random key inside the DPAPI header.
    // Its page number is unique under that key and authenticates page order.
    internal sealed class CacheCipher : IDisposable {
        internal const int TagSize=16;
        const int NonceSize=12;
        IntPtr algorithm,key;
        readonly byte[] nonce=new byte[NonceSize];
        readonly byte[] tag=new byte[TagSize];
        GCHandle pinnedNonce,pinnedTag;
        [StructLayout(LayoutKind.Sequential)]
        struct AuthInfo {
            internal int size,version;
            internal IntPtr nonce;
            internal int nonceSize;
            internal IntPtr aad;
            internal int aadSize;
            internal IntPtr tag;
            internal int tagSize;
            internal IntPtr mac;
            internal int macSize,totalAAD;
            internal long totalData;
            internal int flags;
        }
        [DllImport("bcrypt.dll",CharSet=CharSet.Unicode)]
        static extern int BCryptOpenAlgorithmProvider(out IntPtr handle,string algorithm,string provider,int flags);
        [DllImport("bcrypt.dll",CharSet=CharSet.Unicode)]
        static extern int BCryptSetProperty(IntPtr handle,string name,string value,int length,int flags);
        [DllImport("bcrypt.dll")]
        static extern int BCryptGenerateSymmetricKey(IntPtr algorithm,out IntPtr key,IntPtr obj,int objSize,byte[] secret,int length,int flags);
        [DllImport("bcrypt.dll")]
        static extern int BCryptEncrypt(IntPtr key,byte[] src,int count,ref AuthInfo auth,IntPtr iv,int ivSize,[Out] byte[] dest,int capacity,out int written,int flags);
        [DllImport("bcrypt.dll")]
        static extern int BCryptDecrypt(IntPtr key,byte[] src,int count,ref AuthInfo auth,IntPtr iv,int ivSize,[Out] byte[] dest,int capacity,out int written,int flags);
        [DllImport("bcrypt.dll")]
        static extern int BCryptDestroyKey(IntPtr key);
        [DllImport("bcrypt.dll")]
        static extern int BCryptCloseAlgorithmProvider(IntPtr algorithm,int flags);

        static void Require(int status){if(status!=0)throw new CryptographicException(status);}
        internal static byte[] NewSecret(){
            var data=new byte[32];
            using(var rng=RandomNumberGenerator.Create())rng.GetBytes(data);
            return data;
        }
        internal CacheCipher(byte[] secret){
            try{
                if(secret.Length!=32)throw new CryptographicException();
                Require(BCryptOpenAlgorithmProvider(out algorithm,"AES",null,0));
                const string mode="ChainingModeGCM";
                Require(BCryptSetProperty(algorithm,"ChainingMode",mode,(mode.Length+1)*2,0));
                Require(BCryptGenerateSymmetricKey(algorithm,out key,IntPtr.Zero,0,secret,secret.Length,0));
                pinnedNonce=GCHandle.Alloc(nonce,GCHandleType.Pinned);
                pinnedTag=GCHandle.Alloc(tag,GCHandleType.Pinned);
            }catch{Dispose();throw;}
            finally{Array.Clear(secret,0,secret.Length);}
        }
        AuthInfo Info(int page){
            if(page<=0)throw new CryptographicException();
            Buffer.BlockCopy(BitConverter.GetBytes(page),0,nonce,NonceSize-4,4);
            return new AuthInfo{size=Marshal.SizeOf(typeof(AuthInfo)),version=1,
                nonce=pinnedNonce.AddrOfPinnedObject(),nonceSize=NonceSize,
                tag=pinnedTag.AddrOfPinnedObject(),tagSize=TagSize};
        }
        internal byte[] Seal(byte[] src,int length,int page){
            var result=new byte[length+TagSize];
            var info=Info(page);
            int written;
            Require(BCryptEncrypt(key,src,length,ref info,IntPtr.Zero,0,result,length,out written,0));
            if(written!=length)throw new CryptographicException();
            Buffer.BlockCopy(tag,0,result,length,TagSize);
            return result;
        }
        internal byte[] Open(byte[] data,int page){
            int length=data.Length-TagSize;
            if(length<=0)throw new CryptographicException();
            var result=new byte[length];
            Buffer.BlockCopy(data,length,tag,0,TagSize);
            var info=Info(page);
            int written;
            Require(BCryptDecrypt(key,data,length,ref info,IntPtr.Zero,0,result,length,out written,0));
            if(written!=length)throw new CryptographicException();
            return result;
        }
        public void Dispose(){
            if(pinnedNonce.IsAllocated)pinnedNonce.Free();
            if(pinnedTag.IsAllocated)pinnedTag.Free();
            if(key!=IntPtr.Zero){BCryptDestroyKey(key);key=IntPtr.Zero;}
            if(algorithm!=IntPtr.Zero){BCryptCloseAlgorithmProvider(algorithm,0);algorithm=IntPtr.Zero;}
        }
    }
}
