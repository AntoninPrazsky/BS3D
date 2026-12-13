using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Content;
using Microsoft.Xna.Framework.Graphics;
using System;
using System.Collections.Generic;

namespace Prazsky.Core.Render
{
    /// <summary>
    /// The volcano (#223, redrawn from references in #509): the flank of an erupting cone on a camera-centred grid,
    /// its crusted lava rivers and the lake in its crater, the fountains, the plume and the blaze over the crater, the
    /// drifting ash, the eruption on its own clock and the lamps that ride the flows. Moved out of
    /// <see cref="SceneRenderer"/> whole in #580; the renderer's public <c>Volcano*</c> queries forward here, and its
    /// <c>TryGetSceneEvent</c> and <c>TryGetGroundGlow</c> ask the backdrop. Its terrain draw is its own and not a
    /// <see cref="TerrainPass"/>: it leaves the blend state as it found it where the pass states opaque and restores
    /// alpha. See "The volcano" in docs/scenes.md.
    /// </summary>
    internal sealed class VolcanoBackdrop : Backdrop
    {
        private VolcanoSceneConfig _volcanoConfig = new();

        private readonly GraphicsDevice _graphicsDevice;

        private readonly Effect _volcanoEffect;
        private VertexBuffer _volcanoVertexBuffer; //not readonly: a tier's crossing rebuilds it (EnsureVolcanoGrid, #540)

        //The grid in blocks (TerrainGridCache.Order.Blocks), so only the blocks the lens sees are drawn (#1032): the grid closes
        //round the camera, and every vertex of it ran the land's figures and three heights (#748) whether it was in front of
        //the lens or behind it
        private TerrainGridCache.Grid _volcanoGrid;
        private readonly BoundingFrustum _terrainFrustum = new(Matrix.Identity);

        //The mountain's density and extent: the flank carries a summit against the sky, so it wants the
        //craggy grid rather than the desert's, and it needs the same 32-bit index buffer (TerrainGridCache).
        private const int VOLCANO_GRID_N = 360;

        //The reduced program's grid (#540): half the vertices, a 4.7-unit cell against 3.3. Measured on the APU at Low,
        //360 -> 256 is 0.9 ms by itself; 256 -> 192 measured a further 0.3-0.55 and was not taken - the 6.3-unit
        //cell's cone was never photographed, and 256 already puts Caldera under the budget.
        private const int VOLCANO_GRID_N_REDUCED = 256;
        private const float VOLCANO_EXTENT = 1200f;

        //Where a 16-bit index buffer runs out: four vertices a particle over 65 536 addressable ones. The
        //mountain's snow silently trusted a config to stay under a limit like this; a volcano's counts are
        //dials from day one (#209 defends a 75 FPS budget this scene spends particles against), so the cap
        //is stated rather than assumed.
        private const int MAX_BILLBOARD_PARTICLES = 16000;

        //The rivers, the vents, the eruption's clock and the lamps on the flows (#795): solved once from the config
        //(BuildVolcanoBuffers), and the figures the shader draws the flows from are the ones the scene lights ride,
        //which is what keeps a lamp on the river it is lighting. Its own class so a host with no backdrop can solve them.
        private VolcanoLava _lava;

        //The lava fountains and the smoke plume: ONE static billboard buffer, its first PlumeFraction drawn
        //as the plume and the rest as the jets, so neither pass pays for the other's particles. Animated
        //entirely in the vertex shader, so it is rebuilt only when a config is applied and never per frame.
        private readonly Effect _fountainEffect;
        private VertexBuffer _fountainVertexBuffer;
        private IndexBuffer _fountainIndexBuffer;
        private int _plumeQuads, _jetQuads;

        //Cached at load: the by-name Techniques indexer is a linear scan and this pass selects between the
        //three of them every frame (BestPractices.md §1).
        private readonly EffectTechnique _plumeTechnique, _plumeReducedTechnique, _jetTechnique, _glowTechnique;

        //The eruption over the jets' longest flight (#1260): sixteen samples _eruptionPastStep apart on fixed instants of
        //the clock, the newest first, four to a vector, so each blob flies at the eruption of the moment it was thrown
        //(LavaFountain.fx's EruptionPast0 says why, and why the instants are fixed, #1321). Cached at load like the
        //techniques; set every frame.
        private readonly EffectParameter _eruptionPast0, _eruptionPast1, _eruptionPast2, _eruptionPast3, _eruptionPastLead;

        //LavaFountain.fx's: the last sample's index, and a blob's life as BlobLife times LIFE_SHORTEST plus up to LIFE_SPREAD
        private const int ERUPTION_PAST_LAST = 15;
        private const float LIFE_SHORTEST = 0.55f;
        private const float LIFE_SPREAD = 0.9f;

        //Seconds between two samples: the longest flight over ERUPTION_PAST_LAST - 1 steps, so the oldest blob is read
        //inside the samples even when the newest stands a whole step ahead of now. Set with the config.
        private float _eruptionPastStep = 0.25f;

        //The steam of the fumaroles on the lava field (#679): its own billboard buffer through LavaFountain.fx's
        //Steam technique, and the vents it rises from
        private const int MAX_FUMAROLES = 12;
        private readonly EffectTechnique _steamTechnique;
        private VertexBuffer _steamVertexBuffer;
        private IndexBuffer _steamIndexBuffer;
        private int _steamQuads;
        private readonly Vector3[] _fumarolePosition = new Vector3[MAX_FUMAROLES];
        private readonly float[] _fumaroleStrength = new float[MAX_FUMAROLES];

        //What stands on the lava field (#679's second step): blocks, bombs and the spatter cones under the strongest
        //fumaroles, drawn through the planted scenes' shared material and cast into the sun's map
        private readonly PlantPass _plants;
        private VolcanoPlanting _planting;

        //What stands on the land past the field (#748): the snags, the woods and the village, by quarters round the arena so a
        //frame draws only the quarters its camera looks into, and the frustum that asks (one, its matrix set per frame)
        private VolcanoCountryPlanting _country;
        private readonly List<ScatterBucket> _countryVisible = new();
        private readonly BoundingFrustum _countryFrustum = new(Matrix.Identity);
        private float _sceneDetail = 1f;

        //How many of the fumaroles stand on a spatter cone, the strongest first, and the cones' figures
        private const int SPATTER_CONES = 3;
        private const float CONE_RADIUS = 6f, CONE_HEIGHT = 4f;

        //The drifting ash, on the snowfall's machinery in its own shader (Ash.fx says why it is not Snow.fx).
        private readonly Effect _ashEffect;
        private VertexBuffer _ashVertexBuffer;
        private IndexBuffer _ashIndexBuffer;

        //Look/tuning parameters live in VolcanoSceneConfig; the backdrop reads them from _volcanoConfig.

        /// <summary>
        /// The volcano's layers (#540), which <see cref="SceneRenderer.VolcanoLayers"/> forwards to: a measurement dial
        /// the Testbed sets and every other caller leaves at <see cref="VolcanoLayer.All"/>.
        /// </summary>
        public VolcanoLayer Layers { get; set; } = VolcanoLayer.All;

        /// <summary>
        /// Loads the three effects, takes the grid, pushes the config and solves the rivers, the vents and the
        /// particle buffers.
        /// </summary>
        public VolcanoBackdrop(BackdropServices services, ContentManager content) : base(services)
        {
            _graphicsDevice = services.GraphicsDevice;

            //--- Volcano (#223, redrawn from references in #509): the fifteenth scene — the flank of an erupting
            //cone, its crusted lava rivers, the rivulets down it and the lake in its crater. The mountain's grid
            //density, because this terrain carries a summit against the sky; the fountains, the plume and the ash
            //are billboard buffers over two more effects, all animated in their vertex shaders and rebuilt only
            //when a config is applied.
            _volcanoEffect = content.Load<Effect>("Shaders/Volcano");
            _fullTechnique = _volcanoEffect.Techniques["Volcano"];
            _mediumTechnique = _volcanoEffect.Techniques["VolcanoMedium"];
            _reducedTechnique = _volcanoEffect.Techniques["VolcanoReduced"];
            _fullDepth = TerrainGridCache.DepthTwin(_volcanoEffect, _fullTechnique);
            EnsureVolcanoGrid(VOLCANO_GRID_N);

            _fountainEffect = content.Load<Effect>("Shaders/LavaFountain");
            _plumeTechnique = _fountainEffect.Techniques["Plume"];
            _plumeReducedTechnique = _fountainEffect.Techniques["PlumeReduced"];
            _steamTechnique = _fountainEffect.Techniques["Steam"];
            _jetTechnique = _fountainEffect.Techniques["Fountain"];
            _glowTechnique = _fountainEffect.Techniques["Glow"];
            _eruptionPast0 = _fountainEffect.Parameters["EruptionPast0"];
            _eruptionPast1 = _fountainEffect.Parameters["EruptionPast1"];
            _eruptionPast2 = _fountainEffect.Parameters["EruptionPast2"];
            _eruptionPast3 = _fountainEffect.Parameters["EruptionPast3"];
            _eruptionPastLead = _fountainEffect.Parameters["EruptionPastLead"];
            _ashEffect = content.Load<Effect>("Shaders/Ash");
            _plants = new PlantPass(services, content);

            ApplyVolcanoParameters();
            BuildVolcanoBuffers();
        }

        /// <inheritdoc/>
        public override SceneKind Kind => SceneKind.Volcano;

        /// <inheritdoc/>
        public override SceneConfig Config => _volcanoConfig;

        /// <summary>
        /// Pushes the volcano's static tuning into <c>Volcano.fx</c>, <c>LavaFountain.fx</c> and <c>Ash.fx</c>.
        /// The rivers' bearings, the vents and the two particle buffers depend on the terrain, so they are
        /// <see cref="BuildVolcanoBuffers"/>'s and are solved after this.
        /// </summary>
        private void ApplyVolcanoParameters()
        {
            VolcanoSceneConfig volcano = _volcanoConfig;

            _volcanoEffect.Parameters["VolcanoLevelY"].SetValue(volcano.LevelY);
            _volcanoEffect.Parameters["ClearingRadius"].SetValue(volcano.ClearingRadius);
            _volcanoEffect.Parameters["ClearingTransition"].SetValue(MathF.Max(volcano.ClearingTransition, 1f));
            _volcanoEffect.Parameters["ConeCenterXZ"].SetValue(volcano.ConeCenter.ToVector2());
            _volcanoEffect.Parameters["ConeRadius"].SetValue(MathF.Max(volcano.ConeRadius, 1f));
            _volcanoEffect.Parameters["ConeHeight"].SetValue(volcano.ConeHeight);
            _volcanoEffect.Parameters["ConeProfile"].SetValue(MathF.Max(volcano.ConeProfile, 0.1f));
            _volcanoEffect.Parameters["CraterRadius"].SetValue(MathF.Max(volcano.CraterRadius, 1f));
            _volcanoEffect.Parameters["CraterDepth"].SetValue(volcano.CraterDepth);
            _volcanoEffect.Parameters["GullyDepth"].SetValue(volcano.GullyDepth);

            //ROUNDED, and the shader says why: every bearing term is a multiple of this figure, and only an
            //integer multiple of atan2's angle closes across the ±π seam. A fractional count leaves a straight
            //scar running from the crater to the horizon. Rounded here rather than in the shader because it is
            //a per-config decision, not a per-vertex one.
            _volcanoEffect.Parameters["GullyCount"].SetValue(MathF.Round(MathF.Max(volcano.GullyCount, 1f)));

            _volcanoEffect.Parameters["ScoriaRelief"].SetValue(volcano.ScoriaRelief);
            _volcanoEffect.Parameters["RiverWidth"].SetValue(MathF.Max(volcano.RiverWidth, 0.5f));
            _volcanoEffect.Parameters["RiverWander"].SetValue(volcano.RiverWander);
            _volcanoEffect.Parameters["RiverSpeed"].SetValue(volcano.RiverSpeed);
            _volcanoEffect.Parameters["HaloWidth"].SetValue(MathF.Max(volcano.HaloWidth, 1.05f));
            _volcanoEffect.Parameters["RockColor"].SetValue(volcano.RockColor.ToVector3());
            _volcanoEffect.Parameters["RockColorLight"].SetValue(volcano.RockColorLight.ToVector3());
            _volcanoEffect.Parameters["ScoriaColor"].SetValue(volcano.ScoriaColor.ToVector3());
            _volcanoEffect.Parameters["LavaHot"].SetValue(volcano.LavaHot.ToVector3());
            _volcanoEffect.Parameters["LavaCool"].SetValue(volcano.LavaCool.ToVector3());
            _volcanoEffect.Parameters["CrustColor"].SetValue(volcano.CrustColor.ToVector3());
            _volcanoEffect.Parameters["CrustGlow"].SetValue(volcano.CrustGlow);
            _volcanoEffect.Parameters["CrackGlow"].SetValue(volcano.CrackGlow);
            _volcanoEffect.Parameters["PlateSize"].SetValue(MathF.Max(volcano.PlateSize, 0.1f));
            _volcanoEffect.Parameters["SheenStrength"].SetValue(volcano.SheenStrength);
            _volcanoEffect.Parameters["RivuletStrength"].SetValue(volcano.RivuletStrength);
            _volcanoEffect.Parameters["FieldCrackStrength"].SetValue(volcano.FieldCrackStrength);
            _volcanoEffect.Parameters["AmbientStrength"].SetValue(volcano.AmbientStrength);
            _volcanoEffect.Parameters["HorizonHazeDistance"].SetValue(MathF.Max(volcano.HorizonHazeDistance, 1f));
            _volcanoEffect.Parameters["HazeTint"].SetValue(volcano.HazeTint.ToVector3());
            _volcanoEffect.Parameters["HazeStrength"].SetValue(volcano.HazeStrength);
            //Where the deck closes over the dome, for the last fade to the sky as drawn (Volcano.fx's VolcanoFadeToSky, #1164)
            _volcanoEffect.Parameters["CloudHorizonFade"].SetValue(CloudField.HORIZON_FADE);
            //?. because Volcano.fx declares it and reads it nowhere: the OpenGL ES build drops such a uniform (#1059)
            _volcanoEffect.Parameters["WindDirection"]?.SetValue(volcano.Wind.ToVector2());

            //The land past the field (#748): its shape's dials and its colours. The river's course is solved off the land, so
            //it is BuildVolcanoBuffers'.
            VolcanoCountryConfig country = volcano.Country;
            _volcanoEffect.Parameters["FieldReach"].SetValue(country.FieldReach);
            _volcanoEffect.Parameters["FieldLobes"].SetValue(country.FieldLobes);
            _volcanoEffect.Parameters["FrontHeight"].SetValue(country.FrontHeight);
            _volcanoEffect.Parameters["LandRise"].SetValue(country.LandRise);
            _volcanoEffect.Parameters["HillHeight"].SetValue(country.HillHeight);
            _volcanoEffect.Parameters["RidgeHeight"].SetValue(country.RidgeHeight);
            _volcanoEffect.Parameters["DormantCone"].SetValue(new Vector4(country.DormantCone.X, country.DormantCone.Y,
                MathF.Max(country.DormantRadius, 1f), country.DormantHeight));
            _volcanoEffect.Parameters["RiverHalfWidth"].SetValue(country.RiverHalfWidth);
            _volcanoEffect.Parameters["VillageXZ"].SetValue(country.Village.ToVector2());
            _volcanoEffect.Parameters["PastureColor"].SetValue(country.Pasture.ToVector3());
            _volcanoEffect.Parameters["PastureDry"].SetValue(country.PastureDry.ToVector3());
            _volcanoEffect.Parameters["ScorchedColor"].SetValue(country.Scorched.ToVector3());
            _volcanoEffect.Parameters["AshColor"].SetValue(country.Ash.ToVector3());
            _volcanoEffect.Parameters["ForestFloorColor"].SetValue(country.ForestFloor.ToVector3());
            _volcanoEffect.Parameters["HeathColor"].SetValue(country.Heath.ToVector3());
            _volcanoEffect.Parameters["ScreeColor"].SetValue(country.Scree.ToVector3());
            _volcanoEffect.Parameters["SoilColor"].SetValue(country.Soil.ToVector3());
            _volcanoEffect.Parameters["StubbleColor"].SetValue(country.Stubble.ToVector3());
            _volcanoEffect.Parameters["CropColor"].SetValue(country.Crop.ToVector3());
            _volcanoEffect.Parameters["HedgeColor"].SetValue(country.Hedge.ToVector3());
            _volcanoEffect.Parameters["GravelColor"].SetValue(country.Gravel.ToVector3());
            _volcanoEffect.Parameters["LaneColor"].SetValue(country.Lane.ToVector3());
            _volcanoEffect.Parameters["WaterColor"].SetValue(country.Water.ToVector3());
            _volcanoEffect.Parameters["WaterFire"].SetValue(country.WaterFire);

            LavaFountainConfig fountains = volcano.Fountains;

            _fountainEffect.Parameters["LaunchSpeed"].SetValue(fountains.Speed);
            _fountainEffect.Parameters["LaunchSpread"].SetValue(fountains.Spread);
            _fountainEffect.Parameters["BlobGravity"].SetValue(MathF.Max(fountains.Gravity, 0.1f));
            float blobLife = MathF.Max(fountains.Life, 0.1f);
            _fountainEffect.Parameters["BlobLife"].SetValue(blobLife);
            _eruptionPastStep = blobLife * (LIFE_SHORTEST + LIFE_SPREAD) / (ERUPTION_PAST_LAST - 1);
            _fountainEffect.Parameters["EruptionPastRate"].SetValue(1f / _eruptionPastStep);
            _fountainEffect.Parameters["BlobSize"].SetValue(fountains.BlobSize);
            _fountainEffect.Parameters["WindDirection"].SetValue(volcano.Wind.ToVector2());
            _fountainEffect.Parameters["WindDrag"].SetValue(fountains.WindDrag);
            _fountainEffect.Parameters["StreakTime"].SetValue(MathF.Max(fountains.StreakTime, 0f));
            _fountainEffect.Parameters["EruptionBoost"].SetValue(volcano.Eruption.Boost);
            _fountainEffect.Parameters["LavaHot"].SetValue(volcano.LavaHot.ToVector3());
            _fountainEffect.Parameters["LavaCool"].SetValue(volcano.LavaCool.ToVector3());
            _fountainEffect.Parameters["PlumeColor"].SetValue(fountains.PlumeColor.ToVector3());
            _fountainEffect.Parameters["PlumeStrength"].SetValue(fountains.PlumeStrength);
            _fountainEffect.Parameters["PlumeGlow"].SetValue(fountains.PlumeGlow);
            SteamConfig steamLook = volcano.Steam;
            _fountainEffect.Parameters["SteamColor"].SetValue(steamLook.Color.ToVector3());
            _fountainEffect.Parameters["SteamStrength"].SetValue(steamLook.Strength);
            _fountainEffect.Parameters["SteamRise"].SetValue(steamLook.Rise);
            _fountainEffect.Parameters["SteamLife"].SetValue(steamLook.Life);
            _fountainEffect.Parameters["SteamSize"].SetValue(steamLook.Size);
            _fountainEffect.Parameters["SteamGlow"].SetValue(steamLook.Glow);

            //The plume's own figures are derived from the jets' rather than being four more dials: a column
            //rises about a third as fast as a blob is thrown, lives long enough to leave the frame, and its
            //stem is about as wide as the crater it stands in (0.8 of it until #509, which with the head the
            //shader now opens was still a tube next to the references' columns). Deriving them keeps a retuned
            //fountain and its own smoke in proportion, which is what a designer moving Speed actually wants.
            _fountainEffect.Parameters["PlumeRise"].SetValue(fountains.Speed * 0.55f);
            _fountainEffect.Parameters["PlumeSpread"].SetValue(volcano.CraterRadius * 1.1f);
            _fountainEffect.Parameters["PlumeLife"].SetValue(fountains.Life * 7f);
            _fountainEffect.Parameters["PlumeSize"].SetValue(fountains.BlobSize * 5f);

            //The blaze over the crater is sized off the crater it stands in, for the same reason.
            _fountainEffect.Parameters["GlowSize"].SetValue(volcano.CraterRadius * 1.6f);
            _fountainEffect.Parameters["GlowStrength"].SetValue(MathF.Max(fountains.GlowStrength, 0f));

            AshConfig ash = volcano.Ash;

            _ashEffect.Parameters["AshBoxSize"].SetValue(ash.BoxSize.ToVector3());
            _ashEffect.Parameters["AshFallSpeed"].SetValue(ash.FallSpeed);
            _ashEffect.Parameters["AshWind"].SetValue(ash.Wind.ToVector2());
            _ashEffect.Parameters["AshSway"].SetValue(ash.Sway);
            _ashEffect.Parameters["SpeckSize"].SetValue(ash.FlakeSize);
            _ashEffect.Parameters["AshSpin"].SetValue(ash.Spin);
            _ashEffect.Parameters["AshNearFade"].SetValue(MathF.Max(ash.NearFade, 0.1f));
            _ashEffect.Parameters["EmberFraction"].SetValue(ash.EmberFraction);
            _ashEffect.Parameters["AshColor"].SetValue(ash.AshColor.ToVector3());
            _ashEffect.Parameters["EmberColor"].SetValue(ash.EmberColor.ToVector3());
            _ashEffect.Parameters["AshOpacity"].SetValue(ash.Opacity);
        }

        /// <summary>
        /// The fountain's vents or fumaroles, <paramref name="name"/> the prefix of their uniforms: a place and a
        /// strength array each, or under OpenGL ES one <c>&lt;name&gt;Data</c> array of both (#1057), which
        /// LavaFountain.fx declares there because MojoShader's GLSL can index only one array a program. Set when the
        /// volcano is built, never a frame.
        /// </summary>
        private static void SetPlaces(Effect effect, string name, Vector3[] positions, float[] strengths)
        {
            EffectParameter packed = effect.Parameters[name + "Data"];
            if (packed == null)
            {
                effect.Parameters[name + "Position"].SetValue(positions);
                effect.Parameters[name + "Strength"].SetValue(strengths);
                return;
            }

            var data = new Vector4[positions.Length];
            for (int i = 0; i < data.Length; i++) data[i] = new Vector4(positions[i], strengths[i]);
            packed.SetValue(data);
        }

        /// <summary>
        /// (Re)solves everything about the volcano that depends on its terrain — the rivers' bearings and
        /// reaches, the vents the fountains are thrown from — and rebuilds the two particle buffers at the
        /// config's counts. Deterministic: same config, same volcano, every run and in every executable.
        /// </summary>
        private void BuildVolcanoBuffers()
        {
            VolcanoSceneConfig volcano = _volcanoConfig;
            _lava = new VolcanoLava(volcano, Services.SeedOffset);
            Vector2 cone = volcano.ConeCenter.ToVector2();

            _volcanoEffect.Parameters["RiverBearing"].SetValue(_lava.RiverBearing);
            _volcanoEffect.Parameters["RiverReach"].SetValue(_lava.RiverReach);
            _volcanoEffect.Parameters["RiverCount"].SetValue(_lava.RiverCount);

            //The water river past the field (#748): its course, the running length and the levels solved off the land, and
            //where along it the village stands and on which bank (the lane to the village is laid off that)
            VolcanoCountry country = _lava.Country;
            _volcanoEffect.Parameters["RiverPath"].SetValue(country.RiverPath);
            _volcanoEffect.Parameters["RiverPoints"].SetValue(country.RiverPoints);
            Vector2 village = volcano.Country.Village.ToVector2();
            (float villageAcross, float villageAlong, float _) = country.River(village.X, village.Y);
            float villageCourse = villageAcross + VolcanoCountry.MeanderAt(villageAlong);
            _volcanoEffect.Parameters["VillageRiver"].SetValue(new Vector2(villageAlong, villageCourse < 0f ? -1f : 1f));

            SetPlaces(_fountainEffect, "Vent", _lava.VentPosition, _lava.VentStrength);
            _fountainEffect.Parameters["VentCount"].SetValue(_lava.VentCount);

            //--- The particles. One buffer for the fountains: its first slice is the plume and the rest are
            //the jets, drawn as two index ranges over the one buffer (see DrawLavaFountains) so neither pass
            //pays for the other's particles. Both counts are capped where a 16-bit index buffer runs out.
            int total = Math.Clamp(volcano.Fountains.ParticleCount, 0, MAX_BILLBOARD_PARTICLES);
            _plumeQuads = (int)(total * Math.Clamp(volcano.Fountains.PlumeFraction, 0f, 0.9f));
            _jetQuads = total - _plumeQuads;

            Services.BuildBillboardParticles(total, 8831, ref _fountainVertexBuffer, ref _fountainIndexBuffer);
            Services.BuildBillboardParticles(Math.Clamp(volcano.Ash.FlakeCount, 0, MAX_BILLBOARD_PARTICLES), 6491,
                ref _ashVertexBuffer, ref _ashIndexBuffer);

            //--- The fumaroles (#679): vents at rolled bearings and distances on the plain, never on the island, in
            //the cone's crater or on a lava river's line (river 0 is the one that passes the arena), each its own
            //strength so the columns are not a row of equal chimneys
            SteamConfig steam = volcano.Steam;
            Random steamRng = new(6790 + Services.SeedOffset);
            int fumaroles = 0;
            for (int tries = 0; fumaroles < Math.Clamp(steam.VentCount, 0, MAX_FUMAROLES) && tries < 200; tries++)
            {
                float bearing = (float)steamRng.NextDouble() * MathHelper.TwoPi;
                float reach = MathHelper.Lerp(steam.NearestVent, steam.FarthestVent, MathF.Sqrt((float)steamRng.NextDouble()));
                float x = MathF.Cos(bearing) * reach, z = MathF.Sin(bearing) * reach;
                float strength = 0.6f + 0.4f * (float)steamRng.NextDouble();
                if (Vector2.Distance(new Vector2(x, z), cone) < volcano.ConeRadius * 0.35f) continue;
                if (DistanceToRiver(new Vector2(x, z), cone, _lava.RiverBearing[0]) < volcano.RiverWidth * 2.5f) continue;
                if (country.Outside(x, z) > -FIELD_MARGIN) continue;   //a fumarole is the field's, never the land's (#748)
                _fumarolePosition[fumaroles] = new Vector3(x, GroundHeight(x, z) + 0.3f, z);
                _fumaroleStrength[fumaroles] = strength;
                fumaroles++;
            }
            //The strongest few stand on a spatter cone, and steam from its crater (#679's second step)
            var cones = new List<(Vector3 Foot, float Radius, float Height)>();
            var byStrength = new List<int>();
            for (int f = 0; f < fumaroles; f++) byStrength.Add(f);
            byStrength.Sort((a, b) => _fumaroleStrength[b].CompareTo(_fumaroleStrength[a]));
            for (int k = 0; k < Math.Min(SPATTER_CONES, fumaroles); k++)
            {
                int f = byStrength[k];
                float radius = CONE_RADIUS * (0.8f + 0.4f * _fumaroleStrength[f]);
                float coneHeight = CONE_HEIGHT * (0.75f + 0.5f * _fumaroleStrength[f]);
                Vector3 vent = _fumarolePosition[f];
                //Its foot on the lowest ground under it, and the steam out of its crater
                float foot = MathF.Min(GroundHeight(vent.X, vent.Z), MathF.Min(GroundHeight(vent.X + radius, vent.Z),
                    MathF.Min(GroundHeight(vent.X - radius, vent.Z), MathF.Min(GroundHeight(vent.X, vent.Z + radius), GroundHeight(vent.X, vent.Z - radius)))));
                cones.Add((new Vector3(vent.X, foot, vent.Z), radius, coneHeight));
                _fumarolePosition[f] = new Vector3(vent.X, foot + coneHeight * 0.8f, vent.Z);
            }

            bool KeepOut(float x, float z)
            {
                Vector2 p = new(x, z);
                if (Vector2.Distance(p, cone) < volcano.ConeRadius * 0.3f) return true;
                if (country.Outside(x, z) > -FIELD_MARGIN) return true;   //the field's blocks stay on the field (#748)
                for (int r = 0; r < _lava.RiverCount; r++)
                {
                    Vector2 along = new(MathF.Cos(_lava.RiverBearing[r]), MathF.Sin(_lava.RiverBearing[r]));
                    float t = Vector2.Dot(p - cone, along);
                    if (t > 0f && t < _lava.RiverReach[r] && Vector2.Distance(p - cone, along * t) < volcano.RiverWidth * 1.6f) return true;
                }
                for (int f = 0; f < fumaroles; f++)
                    if (Vector2.Distance(p, new Vector2(_fumarolePosition[f].X, _fumarolePosition[f].Z)) < 3f) return true;
                return false;
            }

            _planting?.Dispose();
            _planting = new VolcanoPlanting(_graphicsDevice, GroundHeight, KeepOut, cones, 6795 + Services.SeedOffset);

            //And what stands on the land past it (#748)
            _country?.Dispose();
            _country = new VolcanoCountryPlanting(_graphicsDevice, volcano, country, GroundHeight, 7480 + Services.SeedOffset);

            SetPlaces(_fountainEffect, "Fumarole", _fumarolePosition, _fumaroleStrength);
            _fountainEffect.Parameters["FumaroleCount"].SetValue(Math.Max(fumaroles, 1));
            _steamQuads = fumaroles > 0 ? Math.Clamp(steam.ParticleCount, 0, MAX_BILLBOARD_PARTICLES) : 0;
            Services.BuildBillboardParticles(_steamQuads, 6792, ref _steamVertexBuffer, ref _steamIndexBuffer);
        }

        /// <summary>
        /// The air over the land past the field (#748), which its ground (<c>Volcano.fx</c>'s <c>LandHazeColor</c>) and its plants
        /// haze into: the dome as it is drawn at the horizon (<see cref="SceneFrame.FarSky"/>'s direction.y 0), dimmed to
        /// <see cref="LAND_HAZE_SKY"/>, or the light rig's horizon where a frame hands no drawn dome over.
        /// </summary>
        internal static Vector3 CountryHaze(in SceneFrame frame) =>
            (frame.FarSky != null ? frame.FarSky[SkyLightRig.FAR_SKY_HORIZON] : frame.HorizonLinear) * LAND_HAZE_SKY;

        /// <summary>
        /// How much of the drawn horizon the land's air is (#1164), the land's plants' included. The scene is a night: the far
        /// ranges stand as dark slate against the sky behind them, each a shade paler than the one before, and only the far
        /// field's last fade (<see cref="FarFadeStartLatest"/>, Volcano.fx's VolcanoFadeToSky) takes the farthest into the sky.
        /// At 0.55 a range 900 out was two fifths of the way to the sky's own colour before that fade began, and the owner saw
        /// the horizon's mountains "very light, lighter the farther they are". <c>VolcanoFarHazeTests</c> holds a MODEL of the
        /// shader's arithmetic, against the drawn horizon (<see cref="SceneFrame.FarSky"/> level with the skyline, without the
        /// deck): in it a range stays under 0.6 of that sky out to about 1 050 from the lens. The model is optimistic for ground
        /// over the skyline, where the deck darkens the sky round a crest, and on screen the near ranges measure up to 0.65 of
        /// the sky behind them. Past about 1 100 no air holds a range under 0.6: the last fade, which must be complete by
        /// <see cref="FarField.FAR_FADE_END"/> (#551), has it half sky by then (<c>docs/scenes/volcano.md</c>).
        /// </summary>
        internal const float LAND_HAZE_SKY = 0.32f;

        /// <summary>
        /// Where the flank's and the land's last fade into the drawn sky (<c>FarField.fxh</c>) may begin at the latest (#1164):
        /// where the scene's own haze has finished (<see cref="VolcanoSceneConfig.HorizonHazeDistance"/>), not the far field's
        /// <see cref="FarField.FAR_FADE_START_LATEST"/>. From 600 the fade had a range 1 000 out three fifths of the way to the
        /// sky whatever the land's air was, so the ranges went paler the farther they stood, to the sky's colour at the skyline.
        /// The cap is there for a haze that has made its ground ANOTHER colour by then (the icesheet's teal under a lilac sky);
        /// the land's air here is the drawn horizon itself, dimmed (<see cref="CountryHaze"/>), and the field's pall a dark
        /// shade, so the last few hundred units squeezed into the skyline's pixels run from darker than the sky into it and lay
        /// no line. The fade is still complete by <see cref="FarField.FAR_FADE_END"/>, so the ring's edge never shows (#551).
        /// </summary>
        internal static float FarFadeStartLatest(VolcanoSceneConfig volcano) => MathF.Max(volcano.HorizonHazeDistance, 1f);

        //How far inside the field's edge a fumarole and a block keep (#748): off the front's levee and face, which are its margin
        private const float FIELD_MARGIN = 20f;

        //How far a point stands from a river's line: the ray from the cone's axis along its bearing (#679's vents keep off it)
        private static float DistanceToRiver(Vector2 point, Vector2 cone, float bearing)
        {
            Vector2 along = new(MathF.Cos(bearing), MathF.Sin(bearing));
            Vector2 offset = point - cone;
            float t = MathF.Max(Vector2.Dot(offset, along), 0f);
            return Vector2.Distance(offset, along * t);
        }

        /// <summary><see cref="SceneRenderer.VolcanoGroundHeight"/>.</summary>
        public float GroundHeight(float x, float z) => _lava.GroundHeight(x, z);

        /// <summary><see cref="SceneRenderer.VolcanoEruption"/>.</summary>
        public float Eruption(float time) => _lava.Eruption(time);

        /// <inheritdoc/>
        public override bool TryGetSceneEvent(float time, out SceneEvent staged)
        {
            //Slot 0 is the crater and does not move, so the time is not read for it - see
            //VolcanoLightPosition. The boom comes from the crater and not from the flows: a river
            //front is silent, and the plume is what is heard.
            bool any = _lava.TryGetBurst(time, out int index, out float onset, out float size);
            staged = any ? new SceneEvent(index, onset, LightPosition(0, time), size) : default;
            return any;
        }

        /// <inheritdoc/>
        public override bool TryGetGroundGlow(float time, out Vector3 position, out Vector3 color, out float range)
        {
            VolcanoSceneConfig volcano = _volcanoConfig;
            if (volcano.DeckGlow <= 0f)
            {
                position = default;
                color = default;
                range = 1f;
                return false;
            }

            position = _lava.VentPosition[0];
            //A shade towards the hot end of the lava's range: the cool end alone lit the deck blood-red, where
            //the references' clouds over a crater are orange.
            Vector3 lava = Vector3.Lerp(volcano.LavaCool.ToVector3(), volcano.LavaHot.ToVector3(), 0.15f);
            color = lava * volcano.DeckGlow * (0.55f + 0.9f * Eruption(time));
            range = volcano.DeckGlowRange;
            return true;
        }

        /// <summary><see cref="SceneRenderer.VolcanoLightCount"/>.</summary>
        public int LightCount => _lava.LightCount;

        /// <summary><see cref="SceneRenderer.VolcanoLightRange"/>.</summary>
        public float LightRange => _lava.LightRange;

        /// <summary><see cref="SceneRenderer.VolcanoLightPosition"/>.</summary>
        public Vector3 LightPosition(int index, float time) => _lava.LightPosition(index, time);

        /// <summary><see cref="SceneRenderer.VolcanoLightColor"/>.</summary>
        public Vector3 LightColor(float time, int index) => _lava.LightColor(time, index);

        /// <summary>The flows as figures, for <see cref="SceneRenderer.VolcanoLava"/>.</summary>
        public VolcanoLava Lava => _lava;

        /// <inheritdoc/>
        public override void OnDetailChanged(float sceneDetail)
        {
            //The volcano (#509): the two kinds of hairline the references brought in off the flows - the
            //rivulets down the cone and the cracks in the field - arrived together and are given up together.
            //The flows, the crater's lake and the sheen stay on every tier; they are what the scene is.
            //Since #540 the reduced program is also a coarser grid under it: most of what the vertex program costs is
            //paid per vertex whatever the pixels, and the reduced program's scoria has no octave the finer grid resolves.
            //The program and the grid are taken per draw (SelectProgram), since Medium's tell is FineMeshes, which has no hook.
            //The land's snags, woods and village (#748) are the full tier's: Low keeps the land's ground alone
            _sceneDetail = sceneDetail;
            SelectProgram();
        }

        /// <summary>
        /// (Re)builds the volcano's grid at <paramref name="n"/> vertices a side when it is not that already — once at
        /// load and again only when the tier crosses <see cref="SceneRenderer.SceneDetail"/>'s line, so never per frame.
        /// </summary>
        private void EnsureVolcanoGrid(int n)
        {
            if (_volcanoVertexBuffer != null && _volcanoGridN == n) return;

            //Given back rather than disposed: the grid cache owns it, and at full detail another scene draws the same one
            if (_volcanoGrid != null) Services.ReleaseBlockedGrid(_volcanoGridN, VOLCANO_EXTENT);
            _volcanoGrid = Services.AcquireBlockedGrid(n, VOLCANO_EXTENT);
            _volcanoVertexBuffer = _volcanoGrid.Vertices;
            _volcanoGridN = n;
        }

        private int _volcanoGridN;

        /// <summary>
        /// The flank's program and grid for this frame: <c>VolcanoReduced</c> on the reduced grid at Low
        /// (<see cref="SceneRenderer.SceneDetail"/>), <c>Volcano</c> on the full grid at High and Ultra
        /// (<see cref="SceneRenderer.FineMeshes"/>), and between them Medium's <c>VolcanoMedium</c> (#1037): the full pixel
        /// program over Low's geometry, the reduced grid and the reduced vertex program. Since #748 every vertex works out the
        /// land's figures and three heights, and on the reference APU Medium paid 5.9 ms for it; Low's geometry took 4.5 of
        /// them back (the reduced vertex program alone 2.3, the reduced grid alone 2.55). Retaken only when the answer changes.
        /// </summary>
        private void SelectProgram()
        {
            bool full = _sceneDetail > 0.5f, fine = Services.FineMeshes;
            EffectTechnique wanted = !full ? _reducedTechnique : fine ? _fullTechnique : _mediumTechnique;
            if (wanted == _drawnTechnique) return;

            _volcanoEffect.CurrentTechnique = wanted;
            _drawnTechnique = wanted;
            _drawnDepth = wanted == _fullTechnique ? _fullDepth : null;
            EnsureVolcanoGrid(full && fine ? VOLCANO_GRID_N : VOLCANO_GRID_N_REDUCED);
        }

        private EffectTechnique _drawnTechnique;
        private readonly EffectTechnique _fullTechnique, _mediumTechnique, _reducedTechnique;

        //The authored flank's depth twin (#1097, TerrainGridCache): its depth alone, laid first where the scene supersamples.
        //The other two programs have none: the tiers that draw them do not supersample (a Testbed pin that does draws them
        //in one pass)
        private EffectPass _drawnDepth;
        private readonly EffectPass _fullDepth;

        /// <summary>The flank and what stands on it; the fountains, the plume and the blaze over it are <see cref="DrawBlended"/>.</summary>
        public override void Draw(in SceneFrame frame)
        {
            //The flank first (it writes depth)
            if ((Layers & VolcanoLayer.Terrain) != 0) DrawVolcanoTerrain(frame);
            //What stands on the field (#679), opaque and depth-writing, before anything translucent over it
            if (_planting != null && (Layers & VolcanoLayer.Planting) != 0)
                _plants.Draw(frame, _planting.Buckets, _volcanoConfig.HorizonHazeDistance, detail: true, Services.FineMeshes);
            if (CountryDrawn) DrawCountry(frame);
        }

        /// <summary>
        /// Whether the land's snags, woods and village (#748) are drawn: not at Low (<see cref="SceneRenderer.SceneDetail"/>),
        /// whose land is its ground alone, nor with the layers dial's <see cref="VolcanoLayer.Country"/> off. The chapter intro's
        /// shot of the village asks this (#1127, <see cref="SceneRenderer.VolcanoCountryDrawn"/>), so it is the very test the
        /// draw makes.
        /// </summary>
        public bool CountryDrawn => _country != null && _sceneDetail > 0.5f && (Layers & VolcanoLayer.Country) != 0;

        /// <summary>
        /// The fumaroles' steam, the plume, the jets and the blaze over the flank — part of the far scene rather than
        /// foreground weather, because the cluster hangs in front of the cone and has to occlude it. Only the ash is an
        /// overlay.
        /// </summary>
        public override void DrawBlended(in SceneFrame frame) => DrawLavaFountains(frame);

        /// <summary>
        /// What stands on the land past the field (#748), the quarters round the arena the camera can see and none of the
        /// others: from the play pose most of the land is behind the lens. The list is refilled, never reallocated.
        /// </summary>
        private void DrawCountry(in SceneFrame frame)
        {
            _countryFrustum.Matrix = frame.Camera.View * frame.Camera.Projection;
            _countryVisible.Clear();
            foreach (VolcanoCountryPlanting.Quarter quarter in _country.Quarters)
                if (quarter.Buckets.Length > 0 && _countryFrustum.Intersects(quarter.Bounds)) _countryVisible.AddRange(quarter.Buckets);
            if (_countryVisible.Count == 0) return;

            //Hazed as the ground under it is (Volcano.fx: HorizonHazeDistance, HazeStrength, the horizon tinted down by HazeTint):
            //the plant effect's haze is (d / (distance * 1.5))^2, the ground's HazeStrength * (d / distance)^2, so the distance
            //handed over is the ground's over 1.5 and the root of the strength (1.5 is Acacia.fx's PLANT_HAZE_REACH). Hazed to
            //the bright horizon instead, a spruce wood stood on its dark hillside as pale cones.
            VolcanoSceneConfig volcano = _volcanoConfig;
            float hazeDistance = volcano.HorizonHazeDistance / (1.5f * MathF.Sqrt(MathF.Max(volcano.HazeStrength, 0.01f)));
            _plants.DrawInWeather(frame, _countryVisible, hazeDistance, detail: true, Services.FineMeshes, CountryHaze(frame));
        }

        /// <summary>The drifting ash, unless the layers dial has taken it off.</summary>
        public override void DrawOverlays(in SceneFrame frame)
        {
            if ((Layers & VolcanoLayer.Ash) != 0) DrawAsh(frame);
        }

        /// <summary>
        /// Draws the volcano's flank (#223): the grid pinned to the camera and snapped to a cell so the ground
        /// does not swim, displaced into the cone and its gullies, with the lava rivers drawn as an emissive
        /// band on it and the crust cracking glowing between them. Opaque and depth-writing, drawn first in
        /// the scene block, <see cref="RasterizerState.CullNone"/> (the winding is moot on a heightfield).
        /// </summary>
        private void DrawVolcanoTerrain(in SceneFrame frame)
        {
            SelectProgram();
            float cell = VOLCANO_EXTENT / (_volcanoGridN - 1);
            float originX = MathF.Round(frame.Camera.Position.X / cell) * cell;
            float originZ = MathF.Round(frame.Camera.Position.Z / cell) * cell;

            _volcanoEffect.Parameters["OriginXZ"].SetValue(new Vector2(originX, originZ));
            _volcanoEffect.Parameters["IslandHoleRadius"].SetValue(Services.TerrainHoleRadius);
            _volcanoEffect.Parameters["View"].SetValue(frame.Camera.View);
            _volcanoEffect.Parameters["Projection"].SetValue(frame.Camera.Projection);
            _volcanoEffect.Parameters["CameraPosition"].SetValue(frame.Camera.Position);
            _volcanoEffect.Parameters["SunDirection"].SetValue(frame.SunDirection);
            _volcanoEffect.Parameters["ZenithColor"].SetValue(frame.ZenithLinear);
            _volcanoEffect.Parameters["HorizonColor"].SetValue(frame.HorizonLinear);
            _volcanoEffect.Parameters["SunColor"].SetValue(frame.SunColor);
            _volcanoEffect.Parameters["VolcanoTime"].SetValue(frame.Time);
            _volcanoEffect.Parameters["LandHazeColor"].SetValue(CountryHaze(frame));

            frame.ApplyClouds?.Invoke(_volcanoEffect);

            _graphicsDevice.RasterizerState = RasterizerState.CullNone;

            Services.FarField.Begin(_volcanoEffect, frame, VOLCANO_EXTENT, FarFadeStartLatest(_volcanoConfig));
            _graphicsDevice.SetVertexBuffer(_volcanoVertexBuffer);
            _graphicsDevice.Indices = _volcanoGrid.Indices;

            //A block's box from the field's level less 60 to the highest the cone or the land reaches, with room
            _terrainFrustum.Matrix = frame.Camera.View * frame.Camera.Projection;
            VolcanoCountryConfig country = _volcanoConfig.Country;
            float low = _volcanoConfig.LevelY - 60f;
            float high = _volcanoConfig.LevelY + MathF.Max(_volcanoConfig.ConeHeight,
                country.LandRise + country.RidgeHeight + country.DormantHeight) + 100f;

            //The depth first where the scene supersamples, the flank then shaded on it (#1097, TerrainGridCache); below
            //that the one pass it always was. The flank is opaque under the scene block's alpha blend (its alpha is 1) and
            //on its depth state.
            //⚠ The far ring is NOT laid first here, though every other ring is (FarField.DrawRing): measured one scene a
            //process at the play camera (Testbed, 3840x1500, ssaa 2), the volcano's ring drawn once costs 0.84 ms and its
            //depth pass 0.54, but its program shaded on that depth costs 3.3 more (14.0 ms against 11.0 for the frame),
            //on DepthRead or on the default depth state alike and with the blend opaque too, where the same program drawn
            //a second time over its own finished depth costs 0.57. Why the volcano's ring and no other is not known.
            bool depthFirst = Services.LaysTerrainDepth && _graphicsDevice.DepthStencilState == DepthStencilState.Default;
            TerrainGridCache.DrawSeenBlocks(_graphicsDevice, _volcanoGrid, _terrainFrustum, originX, originZ, VOLCANO_EXTENT, low, high,
                0f, _drawnTechnique.Passes[0], depthFirst ? _drawnDepth : null);
            Services.FarField.DrawRing(_volcanoEffect, new Vector2(originX, originZ), VOLCANO_EXTENT);

            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// The eruption at sixteen instants <see cref="_eruptionPastStep"/> apart, the newest first, four to a vector (#1260),
        /// and how far ahead of <paramref name="time"/> the newest stands. The instants are whole steps of the clock, the
        /// newest the first one after <paramref name="time"/>, so a sample keeps its instant, and its value, from frame to
        /// frame until it is dropped off the end (#1321). Each is a pure function of the clock, a cued burst
        /// (<see cref="VolcanoLava.CueBurst"/>) included. Sixteen evaluations of a hash and a power a frame, and no allocation.
        /// </summary>
        private void SetEruptionPast(float time)
        {
            float step = _eruptionPastStep;

            //In double, so the instants stay whole steps and the lead stays exact however long the clock has run
            double newest = (Math.Floor(time / (double)step) + 1.0) * step;
            _eruptionPastLead.SetValue((float)(newest - time));

            _eruptionPast0.SetValue(EruptionPast(newest, step, 0));
            _eruptionPast1.SetValue(EruptionPast(newest, step, 4));
            _eruptionPast2.SetValue(EruptionPast(newest, step, 8));
            _eruptionPast3.SetValue(EruptionPast(newest, step, 12));
        }

        //Four samples from the first'th step before the newest
        private Vector4 EruptionPast(double newest, float step, int first) => new(
            Eruption((float)(newest - first * step)),
            Eruption((float)(newest - (first + 1) * step)),
            Eruption((float)(newest - (first + 2) * step)),
            Eruption((float)(newest - (first + 3) * step)));

        /// <summary>
        /// Draws the lava fountains and the smoke plume standing over the crater — two index ranges over the
        /// <b>one</b> particle buffer, so the plume pass never touches a jet's vertex and the jet pass never
        /// touches a puff's. Both depth-read (the flank and the cluster hide what is behind them) and writing
        /// no depth; the plume alpha-blended first, the jets additively over it, which is the order those two
        /// have to be drawn in for smoke to sit behind fire rather than over it.
        /// <para>
        /// The eruption envelope goes in here rather than being computed per particle: one figure off the wall
        /// clock (<see cref="SceneRenderer.VolcanoEruption"/>) drives the plume's density and the crater's point light
        /// together, and the jets read its last seconds (<see cref="SetEruptionPast"/>, #1260), each blob the eruption it
        /// was thrown in, which is what makes a burst read as one event that rises and falls back as lava does.
        /// </para>
        /// </summary>
        private void DrawLavaFountains(in SceneFrame frame)
        {
            if (_fountainVertexBuffer == null) return;

            Matrix inverseView = Matrix.Invert(frame.Camera.View);

            _fountainEffect.Parameters["View"].SetValue(frame.Camera.View);
            _fountainEffect.Parameters["Projection"].SetValue(frame.Camera.Projection);
            _fountainEffect.Parameters["CameraPosition"].SetValue(frame.Camera.Position);
            _fountainEffect.Parameters["CameraRight"].SetValue(inverseView.Right);
            _fountainEffect.Parameters["CameraUp"].SetValue(inverseView.Up);
            _fountainEffect.Parameters["FountainTime"].SetValue(frame.Time);
            _fountainEffect.Parameters["Eruption"].SetValue(Eruption(frame.Time));
            SetEruptionPast(frame.Time);

            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;
            _graphicsDevice.SetVertexBuffer(_fountainVertexBuffer);
            _graphicsDevice.Indices = _fountainIndexBuffer;

            //The fumaroles' steam first: nearer the ground and fainter than the plume, alpha-blended the same way
            if (_steamQuads > 0 && _steamVertexBuffer != null && (Layers & VolcanoLayer.Steam) != 0)
            {
                _graphicsDevice.BlendState = BlendState.AlphaBlend;
                _graphicsDevice.SetVertexBuffer(_steamVertexBuffer);
                _graphicsDevice.Indices = _steamIndexBuffer;
                _fountainEffect.CurrentTechnique = _steamTechnique;
                _fountainEffect.CurrentTechnique.Passes[0].Apply();
                _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, _steamQuads * 2);
                _graphicsDevice.SetVertexBuffer(_fountainVertexBuffer);
                _graphicsDevice.Indices = _fountainIndexBuffer;
            }

            if (_plumeQuads > 0 && (Layers & VolcanoLayer.Plume) != 0)
            {
                _graphicsDevice.BlendState = BlendState.AlphaBlend;
                //Low draws half the column, each puff as dense as two and its lumps off the cheaper noise (#1038)
                bool full = _sceneDetail > 0.5f;
                _fountainEffect.CurrentTechnique = full ? _plumeTechnique : _plumeReducedTechnique;
                _fountainEffect.CurrentTechnique.Passes[0].Apply();
                _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, (full ? _plumeQuads : _plumeQuads / 2) * 2);
            }

            if (_jetQuads > 0 && (Layers & VolcanoLayer.Jets) != 0)
            {
                _graphicsDevice.BlendState = BlendState.Additive;
                _fountainEffect.CurrentTechnique = _jetTechnique;
                _fountainEffect.CurrentTechnique.Passes[0].Apply();
                _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, _plumeQuads * 6, _jetQuads * 2);
            }

            //The blaze over the crater (#509): the buffer's first quad, whose corners are all the glow's vertex
            //shader reads - one quad, additive like the jets, so its order against them does not matter.
            if (_volcanoConfig.Fountains.GlowStrength > 0f && (Layers & VolcanoLayer.Glow) != 0)
            {
                _graphicsDevice.BlendState = BlendState.Additive;
                _fountainEffect.CurrentTechnique = _glowTechnique;
                _fountainEffect.CurrentTechnique.Passes[0].Apply();
                _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0, 2);
            }

            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <summary>
        /// Draws the drifting ash: a boxful of specks around the camera, animated entirely in the vertex
        /// shader. Alpha-blended and depth-read but writing no depth, drawn last with the overlays. Volcano
        /// scene only.
        /// </summary>
        private void DrawAsh(in SceneFrame frame)
        {
            if (_ashVertexBuffer == null) return;

            Matrix inverseView = Matrix.Invert(frame.Camera.View);

            _ashEffect.Parameters["View"].SetValue(frame.Camera.View);
            _ashEffect.Parameters["Projection"].SetValue(frame.Camera.Projection);
            _ashEffect.Parameters["CameraPosition"].SetValue(frame.Camera.Position);
            _ashEffect.Parameters["CameraRight"].SetValue(inverseView.Right);
            _ashEffect.Parameters["CameraUp"].SetValue(inverseView.Up);
            _ashEffect.Parameters["AshTime"].SetValue(frame.Time);

            _graphicsDevice.BlendState = BlendState.AlphaBlend;
            _graphicsDevice.DepthStencilState = DepthStencilState.DepthRead;
            _graphicsDevice.RasterizerState = RasterizerState.CullNone;

            _graphicsDevice.SetVertexBuffer(_ashVertexBuffer);
            _graphicsDevice.Indices = _ashIndexBuffer;
            _ashEffect.CurrentTechnique.Passes[0].Apply();
            _graphicsDevice.DrawIndexedPrimitives(PrimitiveType.TriangleList, 0, 0,
                Math.Clamp(_volcanoConfig.Ash.FlakeCount, 0, MAX_BILLBOARD_PARTICLES) * 2);

            _graphicsDevice.DepthStencilState = DepthStencilState.Default;
            _graphicsDevice.RasterizerState = RasterizerState.CullCounterClockwise;
        }

        /// <inheritdoc/>
        public override bool TryGetViewpoint(float bearing, out SceneViewpoint viewpoint)
        {
            //The crater, read off the scene's own solved vent rather than off the cone's centre: slot 0
            //is the crater, it does not move, and it is where the fountain and the plume come from. This
            //is the case the whole table exists for — the old rolled bearing put the cone behind the
            //camera about as often as in front of it.
            viewpoint = new SceneViewpoint(LightPosition(0, 0f), 2.4f, 14f, 160f, "the crater");
            return true;
        }

        /// <inheritdoc/>
        public override IEnumerable<Effect> ShadowReceivers
        {
            get
            {
                yield return _volcanoEffect;
                yield return _plants.Effect;   //the blocks, bombs and cones on the field (#679)
            }
        }

        /// <inheritdoc/>
        public override bool HasShadowCasters => _planting != null;

        /// <summary>The blocks, the bombs and the spatter cones cast into the sun's map (#679), as every planted scene's do.</summary>
        public override void DrawShadowCasters(Matrix shadowViewProjection)
        {
            if (_planting != null) _plants.DrawShadowCasters(shadowViewProjection, _planting.Buckets, Services.FineMeshes);
        }

        /// <inheritdoc/>
        public override bool TryShadowFit(out float groundY, out float below, out float above)
        {
            //Same argument as the mountain: the cone is 140 units of far-away silhouette and the flank
            //under the island is what the map covers.
            groundY = _volcanoConfig.LevelY;
            below = _volcanoConfig.ConeHeight * 0.15f;
            above = _volcanoConfig.ConeHeight * 0.3f;
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetTerrainProbe(out Effect effect, out Func<float, float, float> mirror)
        {
            effect = _volcanoEffect;
            mirror = (x, z) => TerrainMirror.Volcano(x, z, _volcanoConfig);
            return true;
        }

        /// <inheritdoc/>
        public override bool TryGetSolids(out SceneSolids solids)
        {
            //The field as its mirror has it (the grid's density is the tier's, and the field is planted on the exact ground),
            //the blocks and bombs on it and the spatter cones (#1345). The country past the field is not solid
            solids = null;
            if (_lava == null) return false;
            solids = SceneSolids.Volcano(_lava);
            if (_planting != null) solids = solids.With(null, _planting.SolidCylinders, _planting.SolidTriangles);
            return true;
        }

        /// <summary>Frees the particle buffers; the grid is the cache's and the effects the content manager's.</summary>
        public override void Dispose()
        {
            _fountainVertexBuffer?.Dispose();
            _fountainIndexBuffer?.Dispose();
            _ashVertexBuffer?.Dispose();
            _ashIndexBuffer?.Dispose();
            _steamVertexBuffer?.Dispose();
            _steamIndexBuffer?.Dispose();
            _planting?.Dispose();
            _planting = null;
            _country?.Dispose();
            _country = null;
        }
    }
}
