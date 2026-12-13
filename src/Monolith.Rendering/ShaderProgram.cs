using System.Numerics;
using Silk.NET.OpenGL;

namespace Monolith.Rendering;

/// <summary>
/// A compiled vertex + fragment shader pair.
/// Shader sources are written without a #version line; the right header is added at
/// compile time, because Avalonia on Windows usually gives us OpenGL ES 3.0 (via ANGLE)
/// while Linux/macOS give desktop OpenGL 3.3+. The GLSL in between is the same.
/// </summary>
public sealed class ShaderProgram : IDisposable
{
    private readonly GL _gl;
    private readonly Dictionary<string, int> _uniforms = new();

    public uint Handle { get; }

    public ShaderProgram(GL gl, bool isGles, string vertexSource, string fragmentSource)
    {
        _gl = gl;
        string header = isGles
            ? "#version 300 es\nprecision highp float;\n"
            : "#version 330 core\n";

        uint vs = Compile(ShaderType.VertexShader, header + vertexSource);
        uint fs = Compile(ShaderType.FragmentShader, header + fragmentSource);

        Handle = gl.CreateProgram();
        gl.AttachShader(Handle, vs);
        gl.AttachShader(Handle, fs);
        gl.LinkProgram(Handle);
        gl.GetProgram(Handle, ProgramPropertyARB.LinkStatus, out int linked);
        gl.DeleteShader(vs);
        gl.DeleteShader(fs);
        if (linked == 0)
            throw new InvalidOperationException("Shader link failed: " + gl.GetProgramInfoLog(Handle));
    }

    private uint Compile(ShaderType type, string source)
    {
        uint shader = _gl.CreateShader(type);
        _gl.ShaderSource(shader, source);
        _gl.CompileShader(shader);
        _gl.GetShader(shader, ShaderParameterName.CompileStatus, out int ok);
        if (ok == 0)
            throw new InvalidOperationException($"{type} compile failed: " + _gl.GetShaderInfoLog(shader));
        return shader;
    }

    public void Use() => _gl.UseProgram(Handle);

    private int Location(string name)
    {
        if (!_uniforms.TryGetValue(name, out int loc))
            _uniforms[name] = loc = _gl.GetUniformLocation(Handle, name);
        return loc;
    }

    public unsafe void Set(string name, Matrix4x4 value) =>
        // System.Numerics is row-vector/row-major; uploading untransposed gives GLSL the
        // column-vector equivalent, so shaders write "uMatrix * vec4(p, 1.0)".
        _gl.UniformMatrix4(Location(name), 1, false, &value.M11);

    public void Set(string name, Vector3 value) => _gl.Uniform3(Location(name), value.X, value.Y, value.Z);
    public void Set(string name, Vector4 value) => _gl.Uniform4(Location(name), value.X, value.Y, value.Z, value.W);
    public void Set(string name, float value) => _gl.Uniform1(Location(name), value);

    public void Dispose() => _gl.DeleteProgram(Handle);
}
