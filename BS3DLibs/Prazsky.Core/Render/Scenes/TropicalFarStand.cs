using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.Core.Camera;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The jungle on the lagoon's far shore on High and Ultra (#1218, <see cref="TropicalFarStandConfig"/>): the front range's near flank
    /// in broadleaves by the thousand (the daytime forest's far mesh, <see cref="StandBroadleafMesh"/>, in crowded proportions of its
    /// own, a few tall and flat-crowned over the rest) and a fringe of coconut palms along its beach (<see cref="StandPalmMesh"/>),
    /// through <c>Tropical.fx</c>'s <c>TropicalStand</c>, which lights and hazes them as the ground under them is. Below those tiers,
    /// and on the range behind, the jungle is the ground's own painted crowns. It casts no shadow: the sun's map does not reach it.
    /// </summary>
    internal sealed class TropicalFarStand : IDisposable
    {
        private readonly GraphicsDevice _device;
        private readonly Effect _effect;
        private readonly EffectTechnique _technique;
        private readonly EffectParameter _albedo, _bark, _tipLight;
        private readonly Vector3[] _leaves;    //by draw
        private readonly Vector3 _barkColor;
        private readonly float _tip;
        private readonly BoundingFrustum _frustum = new(Matrix.Identity);

        //Four draws: the broadleaf's two rolls of clumps, then the palm's two rolls of fronds. A palm has one detail
        internal const int PALMS = 2;
        private const int DRAWS = 4;
        private readonly IProceduralMesh[] _fine, _coarse;
        private readonly StandInstances[] _instances;

        /// <summary>How many trees stand there, the palms with them.</summary>
        public int Count { get; }

        /// <param name="device">The device the meshes live on.</param>
        /// <param name="tropicalEffect">The land's effect, which has the stand's technique.</param>
        /// <param name="config">The scene.</param>
        /// <param name="ground">The ground as the land's grid draws it (<see cref="TerrainMirror.OnGrid"/>).</param>
        public TropicalFarStand(GraphicsDevice device, Effect tropicalEffect, TropicalSceneConfig config, Func<float, float, float> ground)
        {
            _device = device;
            _effect = tropicalEffect;
            _technique = tropicalEffect.Techniques["TropicalStand"];
            _albedo = tropicalEffect.Parameters["StandAlbedo"];
            _bark = tropicalEffect.Parameters["StandBark"];
            _tipLight = tropicalEffect.Parameters["StandTipLight"];

            TropicalFarStandConfig stand = config.FarStand;
            Vector3 palm = stand.PalmColor.ToVector3();
            _leaves = new[] { stand.JungleColor.ToVector3(), stand.JungleOlive.ToVector3(), palm, palm };
            _barkColor = stand.BarkColor.ToVector3();
            _tip = stand.TipLight;

            IProceduralMesh palm0 = new StandPalmMesh(device, StandPalmMesh.ROLLS[0]), palm1 = new StandPalmMesh(device, StandPalmMesh.ROLLS[1]);
            int roll0 = StandBroadleafMesh.ROLLS[0], roll1 = StandBroadleafMesh.ROLLS[1];
            _fine = new[] { StandBroadleafMesh.Near(device, roll0), StandBroadleafMesh.Near(device, roll1), palm0, palm1 };
            _coarse = new[] { StandBroadleafMesh.Far(device, roll0), StandBroadleafMesh.Far(device, roll1), palm0, palm1 };

            List<StandTree>[] planted = Plant(config, ground);
            _instances = new StandInstances[DRAWS];
            for (int k = 0; k < DRAWS; k++)
            {
                _instances[k] = new StandInstances(device, planted[k], k < PALMS ? StandBroadleafMesh.WIDEST : StandPalmMesh.WIDEST);
                Count += _instances[k].Count;
            }
        }

        /// <summary>
        /// Draws them all through the land's effect, whose view, projection and light the terrain pass has just set; the technique,
        /// the culling, the blend and the depth state it found are put back.
        /// </summary>
        /// <param name="camera">The lens.</param>
        /// <param name="farDetail">Ultra's reach (<see cref="SceneRenderer.FarDetail"/>): the finer broadleaves.</param>
        public void Draw(ICamera camera, bool farDetail)
        {
            _frustum.Matrix = camera.View * camera.Projection;

            EffectTechnique technique = _effect.CurrentTechnique;
            RasterizerState raster = _device.RasterizerState;
            BlendState blend = _device.BlendState;
            DepthStencilState depth = _device.DepthStencilState;

            _device.RasterizerState = RasterizerState.CullCounterClockwise;
            _device.BlendState = BlendState.Opaque;
            _device.DepthStencilState = DepthStencilState.Default;
            _effect.CurrentTechnique = _technique;
            _tipLight.SetValue(_tip);
            _bark.SetValue(_barkColor);

            for (int k = 0; k < DRAWS; k++)
            {
                if (_instances[k].Count == 0) continue;
                _albedo.SetValue(_leaves[k]);
                _technique.Passes[0].Apply();
                _instances[k].Draw(farDetail ? _fine[k] : _coarse[k], _frustum);
            }

            _effect.CurrentTechnique = technique;
            _device.RasterizerState = raster;
            _device.BlendState = blend;
            _device.DepthStencilState = depth;
        }

        public void Dispose()
        {
            foreach (IProceduralMesh mesh in _fine) (mesh as IDisposable)?.Dispose();
            for (int k = 0; k < PALMS; k++) (_coarse[k] as IDisposable)?.Dispose();    //the palms are the fine set's own
            foreach (StandInstances instances in _instances) instances?.Dispose();
        }

        //The highest lens a tree has to be hidden from to be left out, over the arena: well over the raised views (the tour's and
        //the menu's), so what they see of the crest's far side still has its trees
        private const float LENS_Y = 40f;

        //How far round a tree its ground is read to say whether it stands in a gully or on a spur, and the light a unit of hollow takes
        private const float FOLD = 15f, FOLD_LIGHT = 0.11f;

        //How many bearings the skyline is kept for: one is about a tree's cell wide at the far shore, so none is left unread
        private const int BEARINGS = 360;

        /// <summary>
        /// Where they stand, by draw: a jittered grid over the far shore's front range, a palm on its beach and a broadleaf from the
        /// jungle's edge up, and nothing down the crest's far side, which no lens over the arena sees.
        /// </summary>
        internal static List<StandTree>[] Plant(TropicalSceneConfig config, Func<float, float, float> ground)
        {
            TropicalFarStandConfig stand = config.FarStand;
            TropicalTerrainConfig terrain = config.Terrain;
            float water = config.Water.LevelY, spacing = stand.Spacing;
            float inner = terrain.RingRadius - terrain.RingNoise, outer = stand.OuterRadius;

            var planted = new List<StandTree>[DRAWS];
            for (int k = 0; k < planted.Length; k++) planted[k] = new List<StandTree>();

            //Nearest the arena first: the skyline so far says what the ground in front hides, and within a sector the depth test turns
            //away what the nearer trees do
            int cells = (int)MathF.Ceiling(outer / spacing);
            var order = new List<(float Distance, int X, int Z)>();
            for (int gz = -cells; gz < cells; gz++)
                for (int gx = -cells; gx < cells; gx++)
                {
                    float distance = new Vector2((gx + 0.5f) * spacing, (gz + 0.5f) * spacing).Length();
                    if (distance > inner && distance < outer) order.Add((distance, gx, gz));
                }
            order.Sort((p, q) => p.Distance != q.Distance ? p.Distance.CompareTo(q.Distance) : p.X != q.X ? p.X.CompareTo(q.X) : p.Z.CompareTo(q.Z));

            var skyline = new float[BEARINGS];
            Array.Fill(skyline, float.MinValue);
            foreach ((_, int gx, int gz) in order)
            {
                //Every cell rolls dice of its own, so a change to one figure moves no other tree
                Vector2 at = ShaderMath.Hash22(gx + stand.Seed, gz), form = ShaderMath.Hash22(gx + 0.37f, gz + stand.Seed), kind = ShaderMath.Hash22(gx - stand.Seed, gz + 0.71f);
                static float Unit(float dice) => 0.5f * dice + 0.5f;
                float x = (gx + 0.5f + 0.4f * at.X) * spacing, z = (gz + 0.5f + 0.4f * at.Y) * spacing;
                float size = Unit(form.X), tall = Unit(form.Y), tint = Unit(kind.X), yaw = Unit(kind.Y) * MathHelper.TwoPi;
                int roll = ShaderMath.Hash22(gz + 0.13f, gx + stand.Seed).X < 0f ? 0 : 1;

                float y = ground(x, z), r = MathF.Sqrt(x * x + z * z);

                int bearing = (int)((MathF.Atan2(z, x) / MathHelper.TwoPi + 1f) * BEARINGS) % BEARINGS;
                bool hidden = (y + stand.Emergent - LENS_Y) / r < skyline[bearing];
                skyline[bearing] = MathF.Max(skyline[bearing], (y - LENS_Y) / r);

                float over = y - water;
                if (hidden || over < stand.PalmFoot) continue;

                if (over < stand.JungleFoot)
                {
                    //The beach: palms, each leaning its own way, and at its head the scrub the jungle's edge is
                    if (size > stand.PalmShare)
                    {
                        if (over > stand.ScrubFoot)
                            planted[roll].Add(StandTree.Of(World(x, y - 0.5f, z, yaw, 0.04f), 0.3f, MathHelper.Lerp(1.6f, 3f, tall), MathHelper.Lerp(2f, 3.2f, tall), 0.9f + 0.6f * tint));
                        continue;
                    }
                    planted[PALMS + roll].Add(StandTree.Of(World(x, y - 0.3f, z, yaw, 0.04f + 0.2f * tint), MathHelper.Lerp(5.5f, 9.5f, tall), 1f,
                        MathHelper.Lerp(2.8f, 3.8f, size / stand.PalmShare), 0.85f + 0.3f * tint));
                    continue;
                }

                //The jungle: crowded crowns on short trunks, a few standing over the rest with flat pale ones
                bool emergent = tall > 1f - stand.EmergentShare;
                float radius = emergent ? MathHelper.Lerp(3.8f, 5.2f, size) : MathHelper.Lerp(2.7f, 4.6f, size);
                float crown = radius * (emergent ? 0.75f : MathHelper.Lerp(1.1f, 1.7f, tint));
                float trunk = emergent ? stand.Emergent - crown : MathHelper.Lerp(1.2f, 3.4f, tall);

                //A gully is dark and a spur catches the light: a crown's own normals know nothing of the slope it stands on, and
                //without this the trees hid every fold of the hill under them
                float hollow = 0.25f * (ground(x + FOLD, z) + ground(x - FOLD, z) + ground(x, z + FOLD) + ground(x, z - FOLD)) - y;
                float fold = MathHelper.Clamp(1f - hollow * FOLD_LIGHT, 0.5f, 1.35f);
                planted[roll].Add(StandTree.Of(World(x, y - 0.6f, z, yaw, 0.04f), trunk, crown, radius, (emergent ? 1.5f : 0.65f + 0.7f * tint) * fold));
            }

            return planted;
        }

        private static Matrix World(float x, float y, float z, float yaw, float lean) =>
            Matrix.CreateRotationX(lean) * Matrix.CreateRotationY(yaw) * Matrix.CreateTranslation(x, y, z);
    }
}
