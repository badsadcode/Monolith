using Silk.NET.OpenGL;

namespace Monolith.Rendering;

/// <summary>
/// Where the viewport actually draws: a multisampled colour + depth framebuffer that we own.
/// We don't rely on the host (Avalonia) framebuffer having a depth buffer or MSAA; we draw
/// here, resolve the samples into a plain framebuffer, then copy that to the host.
/// </summary>
internal sealed class OffscreenTarget : IDisposable
{
    private readonly GL _gl;
    private readonly uint _samples;
    private uint _msFbo, _msColor, _msDepth;
    private uint _resolveFbo, _resolveColor;

    public int Width { get; private set; }
    public int Height { get; private set; }

    public OffscreenTarget(GL gl, uint samples)
    {
        _gl = gl;
        _samples = samples;
    }

    /// <summary>(Re)creates the buffers if the size changed. Call before drawing each frame.</summary>
    public void EnsureSize(int width, int height)
    {
        if (width == Width && height == Height && _msFbo != 0) return;
        DeleteBuffers();
        Width = width;
        Height = height;

        _msFbo = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _msFbo);
        _msColor = Renderbuffer(_samples, InternalFormat.Rgba8, FramebufferAttachment.ColorAttachment0);
        _msDepth = Renderbuffer(_samples, InternalFormat.Depth24Stencil8, FramebufferAttachment.DepthStencilAttachment);
        Check("multisample");

        _resolveFbo = _gl.GenFramebuffer();
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _resolveFbo);
        _resolveColor = Renderbuffer(0, InternalFormat.Rgba8, FramebufferAttachment.ColorAttachment0);
        Check("resolve");
    }

    private uint Renderbuffer(uint samples, InternalFormat format, FramebufferAttachment attachment)
    {
        uint rb = _gl.GenRenderbuffer();
        _gl.BindRenderbuffer(RenderbufferTarget.Renderbuffer, rb);
        _gl.RenderbufferStorageMultisample(RenderbufferTarget.Renderbuffer, samples, format, (uint)Width, (uint)Height);
        _gl.FramebufferRenderbuffer(FramebufferTarget.Framebuffer, attachment, RenderbufferTarget.Renderbuffer, rb);
        return rb;
    }

    private void Check(string what)
    {
        var status = _gl.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
        if (status != GLEnum.FramebufferComplete)
            throw new InvalidOperationException($"Viewport {what} framebuffer incomplete: {status}");
    }

    public void Bind()
    {
        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, _msFbo);
        _gl.Viewport(0, 0, (uint)Width, (uint)Height);
    }

    /// <summary>Resolve MSAA and copy the image into the host framebuffer.</summary>
    public void PresentTo(uint hostFramebuffer)
    {
        int w = Width, h = Height;
        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _msFbo);
        _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, _resolveFbo);
        _gl.BlitFramebuffer(0, 0, w, h, 0, 0, w, h, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);

        _gl.BindFramebuffer(FramebufferTarget.ReadFramebuffer, _resolveFbo);
        _gl.BindFramebuffer(FramebufferTarget.DrawFramebuffer, hostFramebuffer);
        _gl.BlitFramebuffer(0, 0, w, h, 0, 0, w, h, ClearBufferMask.ColorBufferBit, BlitFramebufferFilter.Nearest);

        _gl.BindFramebuffer(FramebufferTarget.Framebuffer, hostFramebuffer);
    }

    private void DeleteBuffers()
    {
        if (_msFbo == 0) return;
        _gl.DeleteFramebuffer(_msFbo);
        _gl.DeleteFramebuffer(_resolveFbo);
        _gl.DeleteRenderbuffer(_msColor);
        _gl.DeleteRenderbuffer(_msDepth);
        _gl.DeleteRenderbuffer(_resolveColor);
        _msFbo = _resolveFbo = 0;
    }

    public void Dispose() => DeleteBuffers();
}
