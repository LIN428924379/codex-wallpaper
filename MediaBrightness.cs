using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace CodexWallpaper
{
    internal sealed class MediaBrightness : ShaderEffect
    {
        private const string Source = @"
sampler2D image : register(s0);
float strength : register(c0);

float4 main(float2 uv : TEXCOORD0) : COLOR
{
    float4 pixel = tex2D(image, uv);
    pixel.rgb += pixel.rgb * (pixel.a - pixel.rgb) * strength;
    return pixel;
}";

        private static readonly Lazy<PixelShader> SharedShader = new Lazy<PixelShader>(CompileShader);
        private static readonly DependencyProperty InputProperty = RegisterPixelShaderSamplerProperty("Input", typeof(MediaBrightness), 0);
        private static readonly DependencyProperty StrengthProperty = DependencyProperty.Register("Strength", typeof(double), typeof(MediaBrightness),
            new UIPropertyMetadata(0.0, PixelShaderConstantCallback(0)));

        [DllImport("d3dcompiler_47.dll", CharSet = CharSet.Ansi)]
        private static extern int D3DCompile([In] byte[] data, UIntPtr dataLength, string sourceName, IntPtr defines,
            IntPtr include, string entryPoint, string target, uint flags1, uint flags2, out IntPtr code, out IntPtr errors);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate IntPtr BlobPointer(IntPtr blob);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] private delegate UIntPtr BlobSize(IntPtr blob);

        private MediaBrightness(PixelShader shader)
        {
            PixelShader = shader;
            UpdateShaderValue(InputProperty);
            UpdateShaderValue(StrengthProperty);
        }

        internal static MediaBrightness Create()
        {
            PixelShader shader = SharedShader.Value;
            return shader == null ? null : new MediaBrightness(shader);
        }

        internal void SetStrength(int value)
        {
            SetValue(StrengthProperty, 0.90 * value / WallpaperSettings.MaximumBrightness);
        }

        private static PixelShader CompileShader()
        {
            IntPtr code = IntPtr.Zero;
            IntPtr errors = IntPtr.Zero;
            try
            {
                byte[] data = Encoding.ASCII.GetBytes(Source);
                int result = D3DCompile(data, new UIntPtr((uint)data.Length), null, IntPtr.Zero, IntPtr.Zero,
                    "main", "ps_2_0", 0, 0, out code, out errors);
                if (result < 0 || code == IntPtr.Zero)
                    return null;

                IntPtr methods = Marshal.ReadIntPtr(code);
                var getPointer = (BlobPointer)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(methods, 3 * IntPtr.Size), typeof(BlobPointer));
                var getSize = (BlobSize)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(methods, 4 * IntPtr.Size), typeof(BlobSize));
                var bytes = new byte[checked((int)getSize(code).ToUInt64())];
                Marshal.Copy(getPointer(code), bytes, 0, bytes.Length);
                var shader = new PixelShader();
                using (var stream = new MemoryStream(bytes, false))
                    shader.SetStreamSource(stream);
                shader.Freeze();
                return shader;
            }
            catch (DllNotFoundException) { return null; }
            catch (EntryPointNotFoundException) { return null; }
            catch (InvalidOperationException) { return null; }
            finally
            {
                if (errors != IntPtr.Zero) Marshal.Release(errors);
                if (code != IntPtr.Zero) Marshal.Release(code);
            }
        }
    }
}
