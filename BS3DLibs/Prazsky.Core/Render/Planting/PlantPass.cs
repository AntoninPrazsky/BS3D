using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// Draws a list of <see cref="ScatterBucket"/>s through the one plant material every planted scene shares
    /// (<c>Acacia.fx</c>, loaded once by the content manager), lit from the frame's sun and dome, and casts them into the
    /// sun's map. Out of <see cref="MeadowBackdrop"/> (#609) when the forest and the mountains took the island's bank
    /// too (#608): backdrops drawing buckets the same way are one pass, not a copy of it each. The savanna keeps its
    /// own draw, which carries its fires and its per-part parameters.
    /// <para>
    /// The effect is one instance for every scene that loads it, so everything a scene may differ in (its haze
    /// distance above all) is stated every frame, never once at load.
    /// </para>
    /// </summary>
    internal sealed class PlantPass
    {
        private readonly GraphicsDevice _graphicsDevice;
        private readonly BackdropServices _services;

        /// <summary>The shared plant effect, for a backdrop to list among its shadow receivers.</summary>
        public Effect Effect { get; }

        private readonly PlantPrograms _programs;
        private readonly EffectParameter _view, _projection, _camera, _sunDirection, _sunColor, _zenith, _horizon,
            _diffuse, _diffuseDry, _dapple, _bark, _leaves, _addedLight, _haze, _hazeColor, _cloudGain, _shadowViewProjection, _footEarth,
            _stone, _straw, _barkRelief, _crownShade, _lichenLess, _footMoss, _lightPosition, _lightColour, _lightRange, _lightCount,
            _terrainShadowMap, _terrainShadowArea;

        //The land's own baked shadow this pass's draws take (#1226, SetTerrainShadow): none unless its backdrop states one
        private Texture2D _terrainShadow;
        private Vector4 _terrainShadowOver;

        //The scene's point lights this pass's draws take (#1166, SetSceneLights): none unless its backdrop states them
        private int _sceneLights;

        public PlantPass(BackdropServices services, ContentManager content)
        {
            _services = services;
            _graphicsDevice = services.GraphicsDevice;
            Effect = content.Load<Effect>("Shaders/Acacia");
            _view = Effect.Parameters["View"];
            _projection = Effect.Parameters["Projection"];
            _camera = Effect.Parameters["CameraPosition"];
            _sunDirection = Effect.Parameters["SunDirection"];
            _sunColor = Effect.Parameters["SunColor"];
            _zenith = Effect.Parameters["ZenithColor"];
            _horizon = Effect.Parameters["HorizonColor"];
            _diffuse = Effect.Parameters["DiffuseColor"];
            _diffuseDry = Effect.Parameters["DiffuseDry"];
            _dapple = Effect.Parameters["DappleStrength"];
            _bark = Effect.Parameters["BarkStrength"];
            _footEarth = Effect.Parameters["FootEarth"];
            _stone = Effect.Parameters["StoneStrength"];
            _straw = Effect.Parameters["StrawStrength"];
            _barkRelief = Effect.Parameters["BarkRelief"];
            _leaves = Effect.Parameters["LeafStrength"];
            _addedLight = Effect.Parameters["AddedLight"];
            _haze = Effect.Parameters["HorizonHazeDistance"];
            _hazeColor = Effect.Parameters["HazeColor"];
            _cloudGain = Effect.Parameters["CloudCoverageGain"];
            _shadowViewProjection = Effect.Parameters["ShadowViewProjection"];
            _crownShade = Effect.Parameters["CrownShade"];
            _lichenLess = Effect.Parameters["LichenLess"];
            _footMoss = Effect.Parameters["FootMoss"];
            _programs = new PlantPrograms(Effect);
            _lightPosition = Effect.Parameters["SceneLightPosition"];
            _lightColour = Effect.Parameters["SceneLightColor"];
            _lightRange = Effect.Parameters["SceneLightRange"];
            _lightCount = Effect.Parameters["SceneLightCount"];
            _terrainShadowMap = Effect.Parameters["TerrainShadowMap"];
            _terrainShadowArea = Effect.Parameters["TerrainShadowArea"];
        }

        /// <summary>
        /// The shadow the land casts on itself, for what is planted on it (#1226): the outback's baked formations
        /// (<c>TerrainShadow.fxh</c>), <paramref name="area"/> as that include reads it, zero for none. Like the lamps, stated by
        /// this pass round its own draws and taken off after them, because the effect is every planted scene's.
        /// </summary>
        public void SetTerrainShadow(Texture2D baked, Vector4 area)
        {
            _terrainShadow = baked;
            _terrainShadowOver = baked == null ? Vector4.Zero : area;
        }

        /// <summary>
        /// The scene's point lights this pass's draws take from now on (#1166: the forest's lamps on the bank's stones, its ferns
        /// and its broadleaves), the first <paramref name="count"/> of the arrays, at most <see cref="SceneLights.MaxLights"/>; a
        /// count of 0 takes them off. The effect is shared, so every draw states this pass's count and puts 0 back after it: a
        /// scene that never states lights (every other, and the savanna's own draw) never finds another's.
        /// </summary>
        public void SetSceneLights(Vector3[] position, Vector3[] colour, float[] range, int count)
        {
            _sceneLights = System.Math.Clamp(count, 0, SceneLights.MaxLights);
            if (_sceneLights == 0) return;
            _lightPosition?.SetValue(position);
            _lightColour?.SetValue(colour);
            _lightRange?.SetValue(range);
        }

        //Which buckets a draw at this detail and these meshes takes
        internal static bool Drawn(ScatterBucket bucket, bool detail, bool fineMeshes) =>
            !(bucket.DetailOnly && !detail) && !(bucket.LowOnly && detail) && ScatterBucket.DrawnAt(bucket.FineMeshes, fineMeshes);

        /// <summary>
        /// Draws <paramref name="buckets"/> lit from the frame, hazed to <paramref name="hazeDistance"/>; at
        /// <paramref name="detail"/> the full tier's buckets, below it the Low tier's; of a thing drawn in two meshes
        /// (<see cref="ScatterBucket.FineMeshes"/>, #889: the meadow trees' woods) the one <paramref name="fineMeshes"/>
        /// asks for, which is <see cref="SceneRenderer.FineMeshes"/>.
        /// </summary>
        public void Draw(in SceneFrame frame, IReadOnlyList<ScatterBucket> buckets, float hazeDistance, bool detail, bool fineMeshes) =>
            Draw(frame, buckets, hazeDistance, detail, fineMeshes, frame.SunColor, frame.ZenithLinear, frame.HorizonLinear);

        /// <summary>
        /// <see cref="Draw(in SceneFrame, IReadOnlyList{ScatterBucket}, float, bool, bool)"/> under lights the scene states
        /// itself rather than the dome's (#646): the aurora's ground is lit by the glow of its sky, and what stands on
        /// that ground has to be lit by the same glow or it glares.
        /// </summary>
        public void Draw(in SceneFrame frame, IReadOnlyList<ScatterBucket> buckets, float hazeDistance, bool detail, bool fineMeshes,
            Vector3 sunColor, Vector3 zenith, Vector3 horizon) =>
            Draw(frame, buckets, hazeDistance, detail, fineMeshes, sunColor, zenith, horizon, horizon, clouds: false);

        /// <summary>
        /// <see cref="Draw(in SceneFrame, IReadOnlyList{ScatterBucket}, float, bool, bool)"/> in the weather the ground under it
        /// stands in (#748): hazed to <paramref name="hazeColor"/> rather than to the dome's horizon, and the sun shadowed by the
        /// frame's cloud deck (<see cref="SceneFrame.ApplyClouds"/>) as the terrain shaders shadow it. The volcano's land past
        /// its field stands in an ash pall under a storm deck; drawn in full sun and hazed to the bright horizon, its woods
        /// stood on their dark hillsides as pale cones. The forest's dressing stands under an overcast lid (#1121); in full sun
        /// its broadleaves in leaf were the lightest thing in the wood.
        /// </summary>
        public void DrawInWeather(in SceneFrame frame, IReadOnlyList<ScatterBucket> buckets, float hazeDistance, bool detail, bool fineMeshes,
            Vector3 hazeColor) =>
            Draw(frame, buckets, hazeDistance, detail, fineMeshes, frame.SunColor, frame.ZenithLinear, frame.HorizonLinear, hazeColor, clouds: true);

        private void Draw(in SceneFrame frame, IReadOnlyList<ScatterBucket> buckets, float hazeDistance, bool detail, bool fineMeshes,
            Vector3 sunColor, Vector3 zenith, Vector3 horizon, Vector3 hazeColor, bool clouds)
        {
            Effect.CurrentTechnique = _programs.Solid;
            _view.SetValue(frame.Camera.View);
            _projection.SetValue(frame.Camera.Projection);
            _camera.SetValue(frame.Camera.Position);
            _sunDirection.SetValue(frame.SunDirection);
            _sunColor.SetValue(sunColor);
            _zenith.SetValue(zenith);
            _horizon.SetValue(horizon);
            _haze.SetValue(hazeDistance);
            _hazeColor.SetValue(hazeColor);
            _addedLight.SetValue(Vector3.Zero);

            //This pass's lamps, or none (#1166)
            _lightCount?.SetValue(_sceneLights);

            //The land's baked shadow, or none (#1226)
            _terrainShadowMap.SetValue(_terrainShadow);
            _terrainShadowArea.SetValue(_terrainShadowOver);

            //No deck unless asked for (the effect is shared, so a deck one draw states would stay for the next)
            _cloudGain.SetValue(0f);
            if (clouds) frame.ApplyClouds?.Invoke(Effect);
            _leaves.SetValue(0f);

            //The savanna's earth up the trunks' feet is the savanna's (#670): this effect is the one it draws through,
            //and the berm's plants stand in other ground. A rock's dust is its bucket's (#777), stated per draw below
            _footEarth.SetValue(Vector3.Zero);
            _stone.SetValue(0f);
            _straw.SetValue(0f);
            _barkRelief.SetValue(0f);

            //⚠ PUT BACK WHAT WAS FOUND (#667). This pass leaves the states the frame goes on drawing under, and it
            //used to leave Opaque: on the meadow, the mountains and the forest it is the last thing the environment
            //draws, so every translucent surface after it came out solid there and nowhere else - the gun's window pane
            //read as an opaque grey sheet over a queue it was meant to show, and the drain's glass as a dark disc - in
            //all three executables (the forest in no shipped level, but in the menu, the scene picker and the tools).
            BlendState blend = _graphicsDevice.BlendState;
            DepthStencilState depth = _graphicsDevice.DepthStencilState;
            RasterizerState raster = _graphicsDevice.RasterizerState;

            _graphicsDevice.BlendState = BlendState.Opaque;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _frustum.Matrix = frame.Camera.View * frame.Camera.Projection;

            //The leaf cards' depth before anything is shaded (#1299): the wood in front of them is drawn over it, the wood behind is turned away
            bool laid = _programs.LaysLeaves(_services);
            if (laid)
            {
                _graphicsDevice.BlendState = TerrainGridCache.DEPTH_ONLY;
                _graphicsDevice.RasterizerState = RasterizerState.CullNone;
                Effect.CurrentTechnique = _programs.LeafDepth;
                for (int i = 0; i < buckets.Count; i++)
                {
                    ScatterBucket bucket = buckets[i];
                    if (bucket.Leaves <= 0f || !Drawn(bucket, detail, fineMeshes)) continue;
                    _leaves.SetValue(bucket.Leaves);
                    Effect.CurrentTechnique.Passes[0].Apply();
                    DrawBucket(bucket, bucket.Mesh);
                }
                _graphicsDevice.BlendState = BlendState.Opaque;
            }

            for (int i = 0; i < buckets.Count; i++)
            {
                ScatterBucket bucket = buckets[i];
                if (!Drawn(bucket, detail, fineMeshes)) continue;

                _diffuse.SetValue(bucket.Diffuse);
                _diffuseDry.SetValue(bucket.DiffuseDry);
                _dapple.SetValue(bucket.Dapple);
                _bark.SetValue(bucket.Bark);
                _leaves.SetValue(bucket.Leaves);
                _stone.SetValue(bucket.Stone);
                _straw.SetValue(bucket.Straw);
                _barkRelief.SetValue(bucket.BarkRelief);
                _crownShade.SetValue(bucket.CrownShade);
                _lichenLess.SetValue(bucket.LichenLess);
                _footMoss.SetValue(bucket.Mossy ? 1f : 0f);
                _footEarth.SetValue(bucket.FootDust);
                _addedLight.SetValue(bucket.Emissive);
                _graphicsDevice.RasterizerState = bucket.Leaves > 0f ? RasterizerState.CullNone : RasterizerState.CullCounterClockwise;
                _graphicsDevice.DepthStencilState = laid && bucket.Leaves > 0f ? PlantPrograms.ON_LEAF_DEPTH : DepthStencilState.Default;
                Effect.CurrentTechnique = _programs.For(bucket);
                Effect.CurrentTechnique.Passes[0].Apply();
                DrawBucket(bucket, bucket.Mesh);
            }

            //Nothing of a rock's, a bale's or a lit window's stays on the one effect the savanna's own draw shares (it states
            //neither, and its hearth stones' light is stated per draw), its program included: that draw applies whatever
            //technique the effect holds
            Effect.CurrentTechnique = _programs.Solid;
            _addedLight.SetValue(Vector3.Zero);
            _lightCount?.SetValue(0);
            _terrainShadowMap.SetValue((Texture2D)null);
            _terrainShadowArea.SetValue(Vector4.Zero);
            _leaves.SetValue(0f);
            _stone.SetValue(0f);
            _straw.SetValue(0f);
            _barkRelief.SetValue(0f);
            _crownShade.SetValue(Vector3.Zero);
            _lichenLess.SetValue(0f);
            _footMoss.SetValue(0f);
            _footEarth.SetValue(Vector3.Zero);
            _graphicsDevice.BlendState = blend;
            _graphicsDevice.DepthStencilState = depth;
            _graphicsDevice.RasterizerState = raster;
        }

        /// <summary>Casts <paramref name="buckets"/> into the sun's map (#469's path), each as its <see cref="ScatterBucket.CasterMesh"/>:
        /// those whose <see cref="ScatterBucket.CastsShadow"/> says so — by default all but the Low tier's crowns — and of a thing drawn
        /// in two meshes the one <paramref name="fineMeshes"/> asks for, as <see cref="Draw(in SceneFrame, IReadOnlyList{ScatterBucket}, float, bool, bool)"/>
        /// does, or a tree casts twice.</summary>
        public void DrawShadowCasters(Matrix shadowViewProjection, IReadOnlyList<ScatterBucket> buckets, bool fineMeshes)
        {
            _shadowViewProjection.SetValue(shadowViewProjection);
            _frustum.Matrix = shadowViewProjection;

            for (int i = 0; i < buckets.Count; i++)
            {
                ScatterBucket bucket = buckets[i];
                if (!bucket.CastsShadow) continue;
                if (!ScatterBucket.DrawnAt(bucket.FineMeshes, fineMeshes)) continue;
                _leaves.SetValue(bucket.Leaves);
                Effect.CurrentTechnique = _programs.CasterFor(bucket);
                Effect.CurrentTechnique.Passes[0].Apply();
                DrawBucket(bucket, bucket.CasterMesh);
            }

            _leaves.SetValue(0f);
            Effect.CurrentTechnique = _programs.Solid;
        }

        //A bucket whole, or one with cells (#1099) as the runs of them inside this pass's frustum (_frustum). Each run is bound
        //from its first instance (not a base instance, which MonoGame's OpenGL ES backend refuses: InstancedDraws)
        private void DrawBucket(ScatterBucket bucket, IProceduralMesh mesh)
        {
            _graphicsDevice.Indices = mesh.IndexBuffer;
            InstanceCells cells = bucket.Cells;
            if (cells == null)
            {
                InstanceBinding.Set(_graphicsDevice, mesh.VertexBuffer, 0, bucket.Instances, 0);
                _graphicsDevice.DrawInstanced(PrimitiveType.TriangleList, 0, 0, mesh.PrimitiveCount, bucket.Count);
                return;
            }

            int runs = cells.Runs(_frustum);
            for (int r = 0; r < runs; r++)
            {
                InstanceBinding.Set(_graphicsDevice, mesh.VertexBuffer, 0, bucket.Instances, cells.RunStart[r]);
                _graphicsDevice.DrawInstanced(PrimitiveType.TriangleList, 0, 0, mesh.PrimitiveCount, cells.RunCount[r]);
            }
        }

        //The frustum a pass culls a bucket's cells by: the camera's, or the sun's map's box (#1099). One instance, set per pass
        private readonly BoundingFrustum _frustum = new(Matrix.Identity);
    }
}
