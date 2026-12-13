using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Prazsky.BS3D;
using Prazsky.BS3D.GameObjects;
using Prazsky.Core.Camera;
using Prazsky.Core.Render;
using System;
using System.Collections.Generic;

namespace BS3D.Effects
{
    /// <summary>
    /// The four laser emitters mounted inside the drain's funnel (#874): where the floor net is projected from. Four of one
    /// mesh, in five parts (<see cref="LaserEmitterMesh"/>), each part one instanced draw of four: the seat in the gold of the
    /// drain's ring (<see cref="ArenaIsland.DrawGold"/>, #1296), the body in the gun's own metal
    /// (<see cref="CannonRig.STEEL_COLOR"/>, <see cref="CannonRig.FRAME_COLOR"/>) so they read as made by the same hand, and the
    /// lens in a dark red glass of its own (<see cref="LENS_COLOR"/>, #1328). Placed by
    /// <see cref="LaserEmitterRing"/> on the ring just under the rim at the corners' bearings, and aimed per level at the
    /// net's corners - turned there from a rest pose over the opening of a level that reveals the net (<see cref="SetTurn"/>, #933).
    /// <para>
    /// <b>The glow.</b> The lens always carries a faint ember (standby) and takes the net's own brightness when it is up
    /// (<see cref="LaserGrid.IntensityAt"/>), so the glass and the cone that leaves it are one light and pulse together.
    /// It is the renderer's <see cref="InstancedModelRenderer.EmissiveTint"/>, which the glass's alpha does not dim. The caller
    /// says how bright: the net's own light, or the reveal's charge while the housings are still turning to it (#933).
    /// </para>
    /// <para>
    /// <b>Two draws, two places in the frame.</b> The metal is opaque and goes with the gun and the level's crates
    /// (<see cref="DrawBody"/>); the lens is glass and goes with the translucents, after the drain's glass and
    /// <b>before</b> the net (<see cref="DrawLens"/>), writing no depth — the cone starts at the lens's crest, so a lens
    /// that wrote depth would hide the first hand's breadth of every cone behind its own dome. Built and fitted with the
    /// level, lit with the rest of the scene through the host's sky-lit enrolment
    /// (<c>BS3DGame.SessionEmitters</c>).
    /// </para>
    /// </summary>
    internal sealed class LaserEmitters : IDisposable
    {
        //The ember in a lens that has no net to make: a red tinge deep in dark glass, there to say "this is a lamp, and it is
        //off" rather than to light anything. At 0.03 it filled the whole face with an even red, and with a broad highlight over it
        //the lens read as a matte pink disc (#1328). The armed glow is the net's own intensity times ARMED_GLOW, which at the
        //pulse's crest puts the glass far over the glare threshold, as the beams are: the dark glass lights up red with them.
        private const float STANDBY_GLOW = 0.005f;
        private const float ARMED_GLOW = 0.5f;

        //THE LENS'S GLASS (#1328). The owner: the red lens read as matte and opaque, not as a lens; "much darker, still with a
        //red, sinister tinge, more like a laser's aiming lens". It was the gun's window glass (CannonRig.GLASS_COLOR, a dark
        //blue at alpha 0.84) under the old ember and the default broad highlight (exponent 16): the ember filled the face
        //with an even red and the highlight spread a white haze over half the dome, a matte pink disc. Now near-black red
        //glass (sRGB, as every material colour), all but opaque, with a small hard glint (LENS_SPECULAR_POWER) and the sky's
        //reflection on the dome. More sky than LENS_SKY_REFLECTION turned the red plum under a blue sky (1.0 against 2.5 on
        //the same glass). Chosen from ten variants photographed at level 29's lens, at rest and with the net lit.
        private static readonly Vector3 LENS_COLOR = new(0.09f, 0.008f, 0.01f);
        private const float LENS_ALPHA = 0.96f;
        private const float LENS_SPECULAR_POWER = 300f;
        private const float LENS_SKY_REFLECTION = 0.7f;

        private readonly LaserEmitterMesh[] _meshes = new LaserEmitterMesh[5];
        private readonly InstancedModelRenderer _seat, _pedestal, _yoke, _housing, _lens;
        private readonly Vector3 _lensColour;

        //The parts' worlds, rebuilt per level in Fit: the stand frame for the seat, the pedestal and the yoke, the housing's
        //for the housing and the lens
        private readonly ModelInstance[] _stands = new ModelInstance[LaserEmitterRing.COUNT];
        private readonly ModelInstance[] _housings = new ModelInstance[LaserEmitterRing.COUNT];

        private readonly InstancedModelRenderer[] _renderers;
        private bool _fitted;

        //This level's net, which the housings turn between rest and aim over (SetTurn), and where they stand now
        private float _cornerX, _cornerZ, _planeY;
        private float _turn = 1f;

        /// <param name="lensColour">The net's own red (the ceiling alarm's), in linear radiance: what the lens glows.</param>
        public LaserEmitters(GraphicsDevice device, Effect instancingEffect, Vector3 lensColour)
        {
            _lensColour = lensColour;

            _meshes[0] = new LaserEmitterMesh(device, LaserEmitterMesh.Part.Pedestal);
            _meshes[1] = new LaserEmitterMesh(device, LaserEmitterMesh.Part.Yoke);
            _meshes[2] = new LaserEmitterMesh(device, LaserEmitterMesh.Part.Housing);
            _meshes[3] = new LaserEmitterMesh(device, LaserEmitterMesh.Part.Lens);
            _meshes[4] = new LaserEmitterMesh(device, LaserEmitterMesh.Part.Seat);

            //The seat is the ring's own gold, made as the ring's renderer is (ArenaIsland) and drawn through it; the diffuse
            //colour is the Potato path's
            _seat = new InstancedModelRenderer(device, _meshes[4], ArenaIsland.FUNNEL_RIM_COLOR, instancingEffect)
            {
                Metalness = 1f,
                InlaidGoldSeat = true
            };

            //The pedestal and the yoke are the carriage's iron, the housing the barrel's steel; the lens is its own dark glass
            _pedestal = new InstancedModelRenderer(device, _meshes[0], CannonRig.FRAME_COLOR, instancingEffect)
            {
                SpecularAmbientStrength = CannonRig.FRAME_SPECULAR_AMBIENT
            };
            _yoke = new InstancedModelRenderer(device, _meshes[1], CannonRig.FRAME_COLOR, instancingEffect)
            {
                SpecularAmbientStrength = CannonRig.FRAME_SPECULAR_AMBIENT
            };
            _housing = new InstancedModelRenderer(device, _meshes[2], CannonRig.STEEL_COLOR, instancingEffect)
            {
                SpecularAmbientStrength = CannonRig.SPECULAR_AMBIENT_STRENGTH
            };
            _lens = new InstancedModelRenderer(device, _meshes[3], LENS_COLOR, instancingEffect, LENS_ALPHA)
            {
                SpecularAmbientStrength = LENS_SKY_REFLECTION
            };
            _lens.SetMaterialSpecular(Vector3.One, LENS_SPECULAR_POWER);

            _renderers = new[] { _seat, _pedestal, _yoke, _housing, _lens };

            //Their metal worn as the gun's is, with the gun's figures (#1199): the pedestal and the housing turned about their
            //frame's Y and the housing scratched along it, the yoke's boxes every way
            _pedestalWear = new MetalWear(CannonRig.IRON_WEAR, Vector3.Zero, axis: Vector3.Up,
                corners: LaserEmitterMesh.WearCorners(LaserEmitterMesh.Part.Pedestal),
                joinWidth: CannonRig.SMALL_JOIN_WIDTH, edgeWidth: CannonRig.SMALL_EDGE_WIDTH);
            _yokeWear = new MetalWear(CannonRig.IRON_WEAR, Vector3.Zero);
            _housingWear = new MetalWear(CannonRig.STEEL_WEAR, Vector3.Up, axis: Vector3.Up,
                corners: LaserEmitterMesh.WearCorners(LaserEmitterMesh.Part.Housing),
                joinWidth: CannonRig.SMALL_JOIN_WIDTH, edgeWidth: CannonRig.SMALL_EDGE_WIDTH);
        }

        private readonly MetalWear _pedestalWear, _yokeWear, _housingWear;

        /// <summary>How old the metal is (#1253), the gun's own age (<see cref="CannonRig.WearAge"/>): the emitters age with it.</summary>
        public float WearAge
        {
            get => _housingWear.Age;
            set
            {
                _pedestalWear.Age = value;
                _yokeWear.Age = value;
                _housingWear.Age = value;
            }
        }

        /// <summary>
        /// Whether the metal is drawn worn by use (#1199), as <see cref="CannonRig.Worn"/> draws the gun's: on High and Ultra,
        /// set by the host (<c>BS3DGame.SessionEmitters</c>, <c>BS3DGame.ApplyQuality</c>). The lens is glass and never worn.
        /// </summary>
        public bool Worn
        {
            get => _pedestal.Wear != null;
            set
            {
                _pedestal.Wear = value ? _pedestalWear : null;
                _yoke.Wear = value ? _yokeWear : null;
                _housing.Wear = value ? _housingWear : null;
            }
        }

        /// <summary>Every renderer, for the host's sky-lit enrolment.</summary>
        public IReadOnlyList<InstancedModelRenderer> Renderers => _renderers;

        /// <summary>
        /// Mounts the four at this level's net corners' bearings and aims each at its corner (<see cref="LaserGrid.CornerX"/>,
        /// <see cref="LaserGrid.CornerZ"/>, on the net's plane <see cref="LaserGrid.PlaneY"/>). Per level, never per frame:
        /// the matrices are kept.
        /// </summary>
        public void Fit(float cornerX, float cornerZ, float planeY)
        {
            _cornerX = cornerX;
            _cornerZ = cornerZ;
            _planeY = planeY;

            for (int k = 0; k < LaserEmitterRing.COUNT; k++)
                _stands[k] = new ModelInstance(LaserEmitterRing.Stand(k, cornerX, cornerZ), new Vector4(0f, 0f, 0f, 1f));

            _turn = float.NaN;
            SetTurn(1f);

            _fitted = true;
        }

        /// <summary>
        /// Turns the four housings to <paramref name="turn"/> of the way from their rest pose to their aim (#933): 1 is the
        /// aim <see cref="Fit"/> left them at, 0 is <see cref="LaserEmitterRing.RestAxis"/>. A turn about the pins and
        /// nothing else, so it moves no pedestal and no yoke; the four matrices are rewritten in place (nothing is
        /// allocated) and only when the turn has changed, so a level standing at its aim costs nothing a frame.
        /// </summary>
        public void SetTurn(float turn)
        {
            turn = MathHelper.Clamp(turn, 0f, 1f);
            if (turn == _turn) return;

            _turn = turn;

            for (int k = 0; k < LaserEmitterRing.COUNT; k++)
                _housings[k] = new ModelInstance(LaserEmitterRing.HousingTurned(k, _cornerX, _cornerZ, _planeY, turn), new Vector4(0f, 0f, 0f, 1f));
        }

        /// <summary>Where the housings stand between rest (0) and their aim (1).</summary>
        public float Turn => _turn;

        /// <summary>
        /// The emitters' metal, opaque, with the gun's: the seats in the ring's gold as <paramref name="scene"/> has it, then
        /// pedestals, yokes and housings, four instanced draws.
        /// </summary>
        public void DrawBody(ICamera camera, BasicEffectParams effectParams, ArenaIsland island, SceneKind scene)
        {
            if (!_fitted) return;

            island.DrawGold(_seat, _stands, _stands.Length, camera, scene);
            _pedestal.Draw(camera, _stands, _stands.Length, effectParams);
            _yoke.Draw(camera, _stands, _stands.Length, effectParams);
            _housing.Draw(camera, _housings, _housings.Length, effectParams);
        }

        /// <summary>
        /// The four lenses, translucent and writing no depth, glowing with <paramref name="netIntensity"/> over the standby
        /// ember (<see cref="LaserGrid.IntensityAt"/>), and in the net's blue with <paramref name="coolLight"/>
        /// (<see cref="LaserGrid.CoolLight"/>, #1355), so the glass and the light leaving it stay one light. Puts back the depth
        /// state it found.
        /// </summary>
        public void DrawLens(GraphicsDevice device, ICamera camera, BasicEffectParams effectParams, float netIntensity, float coolLight = 0f)
        {
            if (!_fitted) return;

            _lens.EmissiveTint = _lensColour * (STANDBY_GLOW + ARMED_GLOW * netIntensity) + LaserGrid.COOL_COLOR * (ARMED_GLOW * coolLight);

            DepthStencilState depth = device.DepthStencilState;
            device.DepthStencilState = DepthStencilState.DepthRead;

            _lens.Draw(camera, _housings, _housings.Length, effectParams);

            device.DepthStencilState = depth;
        }

        public void Dispose()
        {
            foreach (InstancedModelRenderer renderer in _renderers) renderer.Dispose();
            foreach (LaserEmitterMesh mesh in _meshes) mesh.Dispose();
        }
    }
}
