using System;
using System.Runtime.InteropServices;
using Liberty.Platform.Interop;

namespace Liberty.Graphics.Interop;

public sealed unsafe class ID3D11Device(nint pointer) : ComObject(pointer), IComObject<ID3D11Device>
{
    public static Guid Iid { get; } = new("db6f6ddb-ac77-4e88-8253-819df9bbf140");

    public static ID3D11Device Wrap(nint pointer) => new(pointer);

    public const uint FormatSupportTexture2D = 0x20;

    public const uint FormatSupportShaderSample = 0x200;

    private static int Created<T>(int result, nint created, out T? made) where T : ComObject, IComObject<T>
    {
        made = Com.Wrap<T>(created);
        return result;
    }

    public int CreateBuffer(in BufferDescription description, out ID3D11Buffer? buffer)
    {
        nint created = 0;
        int result;
        fixed (BufferDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, BufferDescription*, SubresourceData*, nint*, int>)Method(3))(Pointer, values, null, &created);
        }
        return Created(result, created, out buffer);
    }

    public int CreateBuffer<T>(in BufferDescription description, ReadOnlySpan<T> contents, out ID3D11Buffer? buffer) where T : unmanaged
    {
        if ((ulong)contents.Length * (ulong)sizeof(T) < description.ByteWidth)
        {
            throw new ArgumentException("the buffer's bytes", nameof(contents));
        }
        nint created = 0;
        int result;
        fixed (BufferDescription* values = &description)
        fixed (T* data = contents)
        {
            SubresourceData initial = new() { SystemMemory = data };
            result = ((delegate* unmanaged[Stdcall]<nint, BufferDescription*, SubresourceData*, nint*, int>)Method(3))(Pointer, values, &initial, &created);
        }
        return Created(result, created, out buffer);
    }

    public int CreateConstantBuffer<T>(out ID3D11Buffer? buffer) where T : unmanaged =>
        CreateBuffer(new BufferDescription
        {
            ByteWidth = (uint)sizeof(T),
            Usage = Usage.Dynamic,
            BindFlags = BindFlags.ConstantBuffer,
            CpuAccessFlags = CpuAccessFlags.Write,
        }, out buffer);

    public int CreateTexture2D(in Texture2DDescription description, out ID3D11Texture2D? texture)
    {
        nint created = 0;
        int result;
        fixed (Texture2DDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, Texture2DDescription*, SubresourceData*, nint*, int>)Method(5))(Pointer, values, null, &created);
        }
        return Created(result, created, out texture);
    }

    public int CreateShaderResourceView(ComObject resource, out ID3D11ShaderResourceView? view)
    {
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, nint, ShaderResourceViewDescription*, nint*, int>)Method(7))(Pointer, resource.Pointer, null, &created);
        return Created(result, created, out view);
    }

    public int CreateShaderResourceView(ComObject resource, in ShaderResourceViewDescription description, out ID3D11ShaderResourceView? view)
    {
        nint created = 0;
        int result;
        fixed (ShaderResourceViewDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, nint, ShaderResourceViewDescription*, nint*, int>)Method(7))(Pointer, resource.Pointer, values, &created);
        }
        return Created(result, created, out view);
    }

    public int CreateRenderTargetView(ComObject resource, out ID3D11RenderTargetView? view)
    {
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, nint, void*, nint*, int>)Method(9))(Pointer, resource.Pointer, null, &created);
        return Created(result, created, out view);
    }

    public int CreateDepthStencilView(ComObject resource, out ID3D11DepthStencilView? view)
    {
        nint created = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, nint, void*, nint*, int>)Method(10))(Pointer, resource.Pointer, null, &created);
        return Created(result, created, out view);
    }

    public int CreateInputLayout(ReadOnlySpan<InputElement> elements, ReadOnlySpan<byte> shaderCode, out ID3D11InputLayout? layout)
    {
        InputElementDescription[] descriptions = new InputElementDescription[elements.Length];
        nint[] names = new nint[elements.Length];
        try
        {
            for (int index = 0; index < elements.Length; index++)
            {
                InputElement element = elements[index];
                names[index] = Marshal.StringToHGlobalAnsi(element.SemanticName);
                descriptions[index] = new InputElementDescription
                {
                    SemanticName = (byte*)names[index],
                    SemanticIndex = element.SemanticIndex,
                    Format = element.Format,
                    InputSlot = element.InputSlot,
                    AlignedByteOffset = element.AlignedByteOffset,
                };
            }
            nint created = 0;
            int result;
            fixed (InputElementDescription* first = descriptions)
            fixed (byte* code = shaderCode)
            {
                result = ((delegate* unmanaged[Stdcall]<nint, InputElementDescription*, uint, void*, nuint, nint*, int>)Method(11))(
                    Pointer, first, (uint)elements.Length, code, (nuint)shaderCode.Length, &created);
            }
            return Created(result, created, out layout);
        }
        finally
        {
            foreach (nint name in names)
            {
                Marshal.FreeHGlobal(name);
            }
        }
    }

    public int CreateVertexShader(ReadOnlySpan<byte> code, out ID3D11VertexShader? shader)
    {
        nint created = 0;
        int result;
        fixed (byte* bytes = code)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, void*, nuint, void*, nint*, int>)Method(12))(Pointer, bytes, (nuint)code.Length, null, &created);
        }
        return Created(result, created, out shader);
    }

    public int CreatePixelShader(ReadOnlySpan<byte> code, out ID3D11PixelShader? shader)
    {
        nint created = 0;
        int result;
        fixed (byte* bytes = code)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, void*, nuint, void*, nint*, int>)Method(15))(Pointer, bytes, (nuint)code.Length, null, &created);
        }
        return Created(result, created, out shader);
    }

    public int CreateBlendState(in BlendDescription description, out ID3D11BlendState? state)
    {
        nint created = 0;
        int result;
        fixed (BlendDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, BlendDescription*, nint*, int>)Method(20))(Pointer, values, &created);
        }
        return Created(result, created, out state);
    }

    public int CreateDepthStencilState(in DepthStencilDescription description, out ID3D11DepthStencilState? state)
    {
        nint created = 0;
        int result;
        fixed (DepthStencilDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, DepthStencilDescription*, nint*, int>)Method(21))(Pointer, values, &created);
        }
        return Created(result, created, out state);
    }

    public int CreateRasterizerState(in RasterizerDescription description, out ID3D11RasterizerState? state)
    {
        nint created = 0;
        int result;
        fixed (RasterizerDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, RasterizerDescription*, nint*, int>)Method(22))(Pointer, values, &created);
        }
        return Created(result, created, out state);
    }

    public int CreateSamplerState(in SamplerDescription description, out ID3D11SamplerState? state)
    {
        nint created = 0;
        int result;
        fixed (SamplerDescription* values = &description)
        {
            result = ((delegate* unmanaged[Stdcall]<nint, SamplerDescription*, nint*, int>)Method(23))(Pointer, values, &created);
        }
        return Created(result, created, out state);
    }

    public int CheckFormatSupport(DxgiFormat format, out uint support)
    {
        uint value = 0;
        int result = ((delegate* unmanaged[Stdcall]<nint, DxgiFormat, uint*, int>)Method(29))(Pointer, format, &value);
        support = value;
        return result;
    }

    public int GetDeviceRemovedReason() =>
        ((delegate* unmanaged[Stdcall]<nint, int>)Method(39))(Pointer);
}
