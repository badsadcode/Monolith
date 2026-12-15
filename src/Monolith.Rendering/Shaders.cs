namespace Monolith.Rendering;

/// <summary>GLSL sources. No #version line: <see cref="ShaderProgram"/> adds it.</summary>
internal static class Shaders
{
    // Full-screen triangle with a vertical gradient: the viewport background.
    public const string BackgroundVertex = """
        out vec2 vUv;
        void main() {
            vec2 p = vec2(float((gl_VertexID << 1) & 2), float(gl_VertexID & 2));
            vUv = p;
            gl_Position = vec4(p * 2.0 - 1.0, 0.0, 1.0);
        }
        """;

    public const string BackgroundFragment = """
        in vec2 vUv;
        uniform vec3 uTop;
        uniform vec3 uBottom;
        out vec4 FragColor;
        void main() {
            FragColor = vec4(mix(uBottom, uTop, vUv.y), 1.0);
        }
        """;

    // Solid shaded meshes: two studio lights plus a sky/ground ambient.
    public const string MeshVertex = """
        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec3 aNormal;
        uniform mat4 uModel;
        uniform mat4 uNormalMatrix;
        uniform mat4 uViewProjection;
        out vec3 vNormal;
        out vec3 vWorld;
        void main() {
            vec4 world = uModel * vec4(aPosition, 1.0);
            vWorld = world.xyz;
            vNormal = mat3(uNormalMatrix) * aNormal;
            gl_Position = uViewProjection * world;
        }
        """;

    public const string MeshFragment = """
        in vec3 vNormal;
        in vec3 vWorld;
        uniform vec3 uBaseColor;
        uniform vec3 uCameraPosition;
        out vec4 FragColor;
        void main() {
            vec3 n = normalize(vNormal);
            vec3 viewDir = normalize(uCameraPosition - vWorld);

            // +Z is up. Key light from front-right above, fill from behind-left.
            vec3 keyDir  = normalize(vec3(0.6, -0.4, 0.9));
            vec3 fillDir = normalize(vec3(-0.7, 0.5, 0.3));
            float key  = max(dot(n, keyDir), 0.0);
            float fill = max(dot(n, fillDir), 0.0) * 0.35;
            vec3 ambient = mix(vec3(0.10, 0.09, 0.14), vec3(0.32, 0.31, 0.38), n.z * 0.5 + 0.5);

            vec3 h = normalize(keyDir + viewDir);
            float spec = pow(max(dot(n, h), 0.0), 48.0) * 0.25;

            vec3 color = uBaseColor * (ambient + key * 0.85 + fill) + spec;
            FragColor = vec4(pow(color, vec3(1.0 / 1.1)), 1.0);
        }
        """;

    // Unlit coloured lines/triangles (grid, axes, wireframe, gizmo), faded out with distance.
    public const string LineVertex = """
        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec4 aColor;
        uniform mat4 uModel;
        uniform mat4 uViewProjection;
        out vec4 vColor;
        out vec3 vWorld;
        void main() {
            vec4 world = uModel * vec4(aPosition, 1.0);
            vWorld = world.xyz;
            vColor = aColor;
            gl_Position = uViewProjection * world;
        }
        """;

    public const string LineFragment = """
        in vec4 vColor;
        in vec3 vWorld;
        uniform vec3 uCameraPosition;
        uniform float uFadeStart;
        uniform float uFadeEnd;
        uniform vec4 uTint; // alpha > 0: replace the vertex colour (gizmo highlight)
        out vec4 FragColor;
        void main() {
            float d = distance(vWorld, uCameraPosition);
            float fade = 1.0 - smoothstep(uFadeStart, uFadeEnd, d);
            vec3 rgb = uTint.a > 0.0 ? uTint.rgb : vColor.rgb;
            FragColor = vec4(rgb, vColor.a * fade);
        }
        """;
}
