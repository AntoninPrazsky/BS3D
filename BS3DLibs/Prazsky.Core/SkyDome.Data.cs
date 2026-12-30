namespace Prazsky.Core
{
    public partial class SkyDome
    {
        //The one dome every sky WAS: the Wings3D "GeoDome1" all eighteen SkyDome*.dae files shared, captured
        //verbatim from the content pipeline's built models (positions, smooth normals and the pipeline's
        //vertex welding included). 92 vertices on 16 latitude rings, radius ~12.5-12.76 - the profile is not
        //a perfect sphere.
        //
        //IT IS NOT DRAWN ANY MORE and this is now a colour table with heights attached. Sixteen rings is far
        //too coarse a gradient - and worse, consecutive rings share a colour, so the sky came out as flat
        //plates joined by ramps and the eye found every join. SkyDome.BuildDrawnDome builds what is drawn and
        //SkyDome.BuildRamp resamples these colours into a smooth one; what stays here is what the LIGHT RIG
        //reads, because ZenithColor and HorizonColor are averages over these 92 entries in this order and
        //every recorded look in the project was derived under the values that averaging produces.
        //
        //Six floats per vertex: position xyz, then normal xyz. Only the Y is read now - the extraction
        //thresholds are shares of the mesh's own vertical extent - and the rest is kept because it is the
        //capture, and a capture with a hole in it is no longer one. The triangle list went with the drawing
        //(its winding is measured off these positions and reproduced by the generator, which is the one thing
        //about it that was load-bearing: CLAUDE.md, "Triangle winding").
        private static readonly float[] GEOMETRY =
        {
            -8.33333302f, -9.08844662f, -2.69990492f, 0.641620994f, 0.737986982f, 0.209040001f,
            -4.55394077f, -9.93318081f, -6.25f, 0.352169991f, 0.799839973f, 0.486036986f,
            -8.33333302f, -6.43647385f, -7.06844187f, 0.644620001f, 0.522557974f, 0.558031023f,
            0f, -9.08844662f, -8.73707485f, -0f, 0.737154007f, 0.675724983f,
            -4.16666698f, -6.43647385f, -10.0870266f, 0.329791993f, 0.522122979f, 0.786527991f,
            -4.16666698f, -11.7404203f, -1.34995198f, 0.326335996f, 0.939254999f, 0.106321f,
            0f, -11.7404203f, -4.3685379f, 0f, 0.938980997f, 0.343968004f,
            -10.8564291f, -5.59016991f, -3.51735902f, 0.847055018f, 0.454239011f, 0.275979996f,
            0f, -5.59016991f, -11.382412f, 0f, 0.453346997f, 0.891333997f,
            0f, -12.5f, 0f, -0f, 1f, -0f,
            -9.31694984f, -6.43647385f, 5.71849012f, 0.728699982f, 0.522718012f, -0.442451f,
            -5.15028286f, -9.08844662f, 7.06844187f, 0.396274f, 0.737471998f, -0.546902001f,
            -7.36843204f, -9.93318081f, 2.38728809f, 0.570134997f, 0.800276995f, -0.185751006f,
            -10.9084749f, -6.43647385f, 0.834316015f, 0.849328995f, 0.522988021f, -0.0715800002f,
            -2.57514191f, -11.7404203f, 3.53422093f, 0.201653004f, 0.93908602f, -0.278304994f,
            -6.70964193f, -5.59016991f, 9.20856476f, 0.522871971f, 0.453687012f, -0.721646011f,
            2.57514191f, -6.43647385f, 10.602663f, -0.194199994f, 0.522023976f, -0.830528975f,
            5.15028286f, -9.08844662f, 7.06844187f, -0.396274f, 0.737471998f, -0.546902001f,
            0f, -9.93318081f, 7.72542477f, 0f, 0.799570978f, -0.60057199f,
            -2.57514191f, -6.43647385f, 10.602663f, 0.194199994f, 0.522023976f, -0.830528975f,
            2.57514191f, -11.7404203f, 3.53422093f, -0.201653004f, 0.93908602f, -0.278304994f,
            6.70964193f, -5.59016991f, 9.20856476f, -0.522871971f, 0.453687012f, -0.721646011f,
            7.36843204f, -9.93318081f, 2.38728809f, -0.570134997f, 0.800276995f, -0.185751006f,
            10.9084749f, -6.43647385f, 0.834316015f, -0.849328995f, 0.522988021f, -0.0715800002f,
            8.33333302f, -9.08844662f, -2.69990492f, -0.641620994f, 0.737986982f, 0.209040001f,
            9.31694984f, -6.43647385f, 5.71849012f, -0.728699982f, 0.522718012f, -0.442451f,
            4.16666698f, -11.7404203f, -1.34995198f, -0.326335996f, 0.939254999f, 0.106321f,
            10.8564291f, -5.59016991f, -3.51735902f, -0.847055018f, 0.454239011f, 0.275979996f,
            4.55394077f, -9.93318081f, -6.25f, -0.352169991f, 0.799839973f, 0.486036986f,
            4.16666698f, -6.43647385f, -10.0870266f, -0.329791993f, 0.522122979f, 0.786527991f,
            8.33333302f, -6.43647385f, -7.06844187f, -0.644620001f, 0.522557974f, 0.558031023f,
            -11.9223728f, 2.34490609f, -3.86271191f, 0.933282971f, -0.191122994f, 0.304064989f,
            -10.9084749f, 6.43647385f, -0.834316015f, 0.849328995f, -0.522988021f, 0.0715800002f,
            -12.5f, 2.14549112f, 1.34995198f, 0.980103016f, -0.169620007f, -0.103083f,
            -9.31694984f, 2.14549112f, -8.41839504f, 0.731649995f, -0.169429004f, 0.66028899f,
            -9.31694984f, 6.43647385f, -5.71849012f, 0.728699982f, -0.522718012f, 0.442451f,
            -10.9084749f, -2.14549112f, -6.23412609f, 0.852809012f, 0.169505f, 0.493948013f,
            -12.5f, -2.14549112f, -1.34995198f, 0.980103016f, 0.169620007f, 0.103083f,
            -10.8564291f, 5.59016991f, 3.51735902f, 0.847055018f, -0.454239011f, -0.275979996f,
            -6.70964193f, 5.59016991f, -9.20856476f, 0.522871971f, -0.453687012f, 0.721646011f,
            -4.16666698f, 6.43647385f, 10.0870266f, 0.329791993f, -0.522122979f, -0.786527991f,
            -2.57514191f, 2.14549112f, 12.2712955f, 0.204587996f, -0.169196993f, -0.96411401f,
            -7.36843204f, 2.34490609f, 10.1127119f, 0.575958014f, -0.190844998f, -0.794889987f,
            -8.33333302f, 6.43647385f, 7.06844187f, 0.644620001f, -0.522557974f, -0.558031023f,
            -10.9084749f, 2.14549112f, 6.23412609f, 0.852809012f, -0.169505f, -0.493948013f,
            -5.15028286f, -2.14549112f, 11.4369802f, 0.399771005f, 0.169242993f, -0.900855005f,
            -9.31694984f, -2.14549112f, 8.41839504f, 0.731649995f, 0.169429004f, -0.66028899f,
            0f, 5.59016991f, 11.382412f, 0f, -0.453346997f, -0.891333997f,
            4.16666698f, 6.43647385f, 10.0870266f, -0.329791993f, -0.522122979f, -0.786527991f,
            7.36843204f, 2.34490609f, 10.1127119f, -0.575958014f, -0.190844998f, -0.794889987f,
            2.57514191f, 2.14549112f, 12.2712955f, -0.204587996f, -0.169196993f, -0.96411401f,
            9.31694984f, -2.14549112f, 8.41839504f, -0.731649995f, 0.169429004f, -0.66028899f,
            5.15028286f, -2.14549112f, 11.4369802f, -0.399771005f, 0.169242993f, -0.900855005f,
            8.33333302f, 6.43647385f, 7.06844187f, -0.644620001f, -0.522557974f, -0.558031023f,
            10.9084749f, 2.14549112f, 6.23412609f, -0.852809012f, -0.169505f, -0.493948013f,
            10.8564291f, 5.59016991f, 3.51735902f, -0.847055018f, -0.454239011f, -0.275979996f,
            9.31694984f, 2.14549112f, -8.41839504f, -0.731649995f, -0.169429004f, 0.66028899f,
            11.9223728f, 2.34490609f, -3.86271191f, -0.933282971f, -0.191122994f, 0.304064989f,
            9.31694984f, 6.43647385f, -5.71849012f, -0.728699982f, -0.522718012f, 0.442451f,
            12.5f, 2.14549112f, 1.34995198f, -0.980103016f, -0.169620007f, -0.103083f,
            10.9084749f, 6.43647385f, -0.834316015f, -0.849328995f, -0.522988021f, 0.0715800002f,
            10.9084749f, -2.14549112f, -6.23412609f, -0.852809012f, 0.169505f, 0.493948013f,
            12.5f, -2.14549112f, -1.34995198f, -0.980103016f, 0.169620007f, 0.103083f,
            6.70964193f, 5.59016991f, -9.20856476f, -0.522871971f, -0.453687012f, 0.721646011f,
            -5.15028286f, 2.14549112f, -11.4369802f, 0.399771005f, -0.169242993f, 0.900855005f,
            0f, 2.34490609f, -12.5f, 0f, -0.190674007f, 0.981652975f,
            -2.57514191f, 6.43647385f, -10.602663f, 0.194199994f, -0.522023976f, 0.830528975f,
            5.15028286f, 2.14549112f, -11.4369802f, -0.399771005f, -0.169242993f, 0.900855005f,
            2.57514191f, 6.43647385f, -10.602663f, -0.194199994f, -0.522023976f, 0.830528975f,
            -2.57514191f, -2.14549112f, -12.2712955f, 0.204587996f, 0.169196993f, 0.96411401f,
            2.57514191f, -2.14549112f, -12.2712955f, -0.204587996f, 0.169196993f, 0.96411401f,
            11.9223728f, -2.34490609f, 3.86271191f, -0.933282971f, 0.191122994f, -0.304064989f,
            7.36843204f, -2.34490609f, -10.1127119f, -0.575958014f, 0.190844998f, 0.794889987f,
            -7.36843204f, -2.34490609f, -10.1127119f, 0.575958014f, 0.190844998f, 0.794889987f,
            -11.9223728f, -2.34490609f, 3.86271191f, 0.933282971f, 0.191122994f, -0.304064989f,
            0f, -2.34490609f, 12.5f, 0f, 0.190674007f, -0.981652975f,
            7.36843204f, 9.93318081f, -2.38728809f, -0.570134997f, -0.800276995f, 0.185751006f,
            8.33333302f, 9.08844662f, 2.69990492f, -0.641620994f, -0.737986982f, -0.209040001f,
            5.15028286f, 9.08844662f, -7.06844187f, -0.396274f, -0.737471998f, 0.546902001f,
            2.57514191f, 11.7404203f, -3.53422093f, -0.201653004f, -0.93908602f, 0.278304994f,
            4.16666698f, 11.7404203f, 1.34995198f, -0.326335996f, -0.939254999f, -0.106321f,
            0f, 12.5f, 0f, 0f, -1f, 0f,
            0f, 9.93318081f, -7.72542477f, 0f, -0.799570978f, 0.60057199f,
            -5.15028286f, 9.08844662f, -7.06844187f, 0.396274f, -0.737471998f, 0.546902001f,
            -2.57514191f, 11.7404203f, -3.53422093f, 0.201653004f, -0.93908602f, 0.278304994f,
            -7.36843204f, 9.93318081f, -2.38728809f, 0.570134997f, -0.800276995f, 0.185751006f,
            -8.33333302f, 9.08844662f, 2.69990492f, 0.641620994f, -0.737986982f, -0.209040001f,
            -4.16666698f, 11.7404203f, 1.34995198f, 0.326335996f, -0.939254999f, -0.106321f,
            -4.55394077f, 9.93318081f, 6.25f, 0.352169991f, -0.799839973f, -0.486036986f,
            0f, 9.08844662f, 8.73707485f, 0f, -0.737154007f, -0.675724983f,
            0f, 11.7404203f, 4.3685379f, -0f, -0.938980997f, -0.343968004f,
            4.55394077f, 9.93318081f, 6.25f, -0.352169991f, -0.799839973f, -0.486036986f,
        };


        //Per-dome vertex colours: 92 sRGB RRGGBB values per dome, vertex order matching GEOMETRY, captured
        //from the built models before the sRGB->linear rewrite. Each dome uses only 9-11 distinct colours,
        //banded by latitude ring (six domes carry a few hand-painted ring exceptions below the horizon),
        //but the table stores the colour per vertex so the reproduction is exact rather than interpreted.
        //Alpha was 255 on every vertex of every dome (PremultiplyVertexColors was therefore a no-op).
        private static readonly string[] PALETTES =
        {
            //Dome 1
            "D6B687D6B687BCCFBAD6B687BCCFBAE4CFA3E4CFA3BCCFBABCCFBAEBBF8EBCCFBAD6B687D6B687BCCFBAE4CFA3BCCFBABCCFBAD6B687D6B687BCCFBAE4CFA3BCCFBAD6B687BCCFBAD6B687BCCFBAE4CFA3BCCFBAD6B687BCCFBABCCFBA48B6E4009ADA48B6E448B6E4009ADA93CACF93CACF009ADA009ADA009ADA48B6E448B6E4009ADA48B6E493CACF93CACF009ADA009ADA48B6E448B6E493CACF93CACF009ADA48B6E4009ADA48B6E448B6E4009ADA48B6E4009ADA93CACF93CACF009ADA48B6E448B6E4009ADA48B6E4009ADA93CACF93CACF93CACF93CACF93CACF93CACF93CACF006BA8006BA8006BA80067A50067A5014B7E006BA8006BA80067A5006BA8006BA80067A5006BA8006BA80067A5006BA8",
            //Dome 2
            "ED5B2FED5B2FFF824BED5B2FFF824BC8462AC8462AFF824BFF824BC8462AFF824BED5B2FED5B2FFF824BC8462AFF824BFF824BED5B2FED5B2FFF824BC8462AFF824BED5B2FFF824BED5B2FFF824BC8462AFF824BED5B2FFF824BFF824BC3777783547EC37777C3777783547EE68C7CE68C7C83547E83547E83547EC37777C3777783547EC37777E68C7CE68C7C83547E83547EC37777C37777E68C7CE68C7C83547EC3777783547EC37777C3777783547EC3777783547EE68C7CE68C7C83547EC37777C3777783547EC3777783547EE68C7CE68C7CE68C7CE68C7CE68C7CE68C7CE68C7C603D79603D79603D79462A66462A664B2D67603D79603D79462A66603D79603D79462A66603D79603D79462A66603D79",
            //Dome 3
            "FBD3D1FBD3D1EDBDCFFBD3D1EDBDCFFFB38CFFB38CEDBDCFEDBDCFEF8A46EDBDCFFBD3D1FBD3D1EDBDCFFFB38CEDBDCFEDBDCFFBD3D1FBD3D1EDBDCFFFB38CEDBDCFFBD3D1EDBDCFFBD3D1EDBDCFFFB38CEDBDCFFBD3D1EDBDCFEDBDCF806EB352549C806EB3806EB352549CCFA1C6CFA1C652549C52549C52549C806EB3806EB352549C806EB3CFA1C6CFA1C652549C52549C806EB3806EB3CFA1C6CFA1C652549C806EB352549C806EB3806EB352549C806EB352549CCFA1C6CFA1C652549C806EB3806EB352549C806EB352549CCFA1C6CFA1C6CFA1C6CFA1C6CFA1C6CFA1C6CFA1C6213169213169213169111F4B111F4B0C1A42213169213169111F4B213169213169111F4B213169213169111F4B213169",
            //Dome 4
            "C64D7EC64D7E8E3AB1C64D7E8E3AB1F2606DF2606D8E3AB18E3AB1E84D4D8E3AB18E3AB1C64D7E8E3AB1F2606D8E3AB18E3AB18E3AB18E3AB18E3AB1F2606D8E3AB18E3AB18E3AB18E3AB18E3AB1F2606D8E3AB1C64D7E8E3AB18E3AB17934724F235B7934727934724F235B913B79913B794F235B4F235B4F235B7934727934724F235B793472913B79913B794F235B4F235B793472793472913B79913B794F235B7934724F235B7934727934724F235B7934724F235B913B79913B794F235B7934727934724F235B7934724F235B913B79913B79913B79913B79913B79913B79913B79381C54381C54381C54361A52361A5228164B381C54381C54361A52381C54381C54361A52381C54381C54361A52381C54",
            //Dome 5
            "E4AAA0E4AAA0CA9AACE4AAA0CA9AACF8AC8EF8AC8ECA9AACCA9AACFFB170CA9AACE4AAA0E4AAA0CA9AACF8AC8ECA9AACCA9AACE4AAA0E4AAA0CA9AACF8AC8ECA9AACE4AAA0CA9AACE4AAA0CA9AACF8AC8ECA9AACE4AAA0CA9AACCA9AACCC69B6CA42B1CC69B6CC69B6CA42B1CA89B6CA89B6CA42B1CA42B1CA42B1CC69B6CC69B6CA42B1CC69B6CA89B6CA89B6CA42B1CA42B1CC69B6CC69B6CA89B6CA89B6CA42B1CC69B6CA42B1CC69B6CC69B6CA42B1CC69B6CA42B1CA89B6CA89B6CA42B1CC69B6CC69B6CA42B1CC69B6CA42B1CA89B6CA89B6CA89B6CA89B6CA89B6CA89B6CA89B6C331AEC331AEC331AEBC2AA7BC2AA7B3239EC331AEC331AEBC2AA7C331AEC331AEBC2AA7C331AEC331AEBC2AA7C331AE",
            //Dome 6 (#681, the desert): a late desert afternoon - the amber sun and ground of the painted dome kept
            //exactly in its bottom fifth, a thin warm haze on the skyline and pale blue straight above it. It was
            //"amber horizon, green band, dark teal zenith", and in the Game the desert's sky measured sea-green (hue
            //168, saturation 0.60) where sixteen references of real desert skies (both local models) all drew pale
            //blue, hue 202-213 at saturation 0.16-0.32. Generated as dome 8 was (#661): colour as a function of each
            //captured vertex's height, t = 0.5 the horizon - (0.000,214,110,35), (0.030,153,112,43),
            //(0.103,193,119,43), (0.136,193,119,43), (0.26,226,196,150), (0.41,238,224,202), (0.50,232,226,214),
            //(0.54,196,210,224), (0.59,160,186,214), (0.66,128,164,204), (0.75,104,144,194), (0.86,88,128,186),
            //(1.00,76,116,178). The first four are the old palette's own bottom rings, so the light rig's
            //HorizonColor (the sun's tint, the ground bounce) is what it was. ⚠ The play camera sees this dome only
            //up to about t = 0.6, ten degrees over the skyline: the first cut kept a pale haze to 0.59 and the
            //desert's sky came out near white (saturation 0.06), whatever the zenith said. The string is that
            //function's output: change the look in the formula, never the digits.
            "C1772BC1772BDDB987C1772BDDB98799702B99702BE3C79CE3C79CD66E23DDB987C1772BC1772BDDB98799702BE3C79CDDB987C1772BC1772BDDB98799702BE3C79CC1772BDDB987C1772BDDB98799702BE3C79CC1772BDDB987DDB9879EB9D5678FC1A3BCD7A3BCD7678FC1EEE0CBEEE0CB6F96C56F96C5678FC1A3BCD79EB9D5678FC1A3BCD7EEE0CBEEE0CB6F96C5678FC19EB9D5A3BCD7EEE0CBEEE0CB678FC1A3BCD76F96C5A3BCD79EB9D5678FC1A3BCD7678FC1EEE0CBEEE0CB6F96C5A3BCD79EB9D5678FC1A3BCD7678FC1EEE0CBEEE0CBEEDFC9EEDFC9EEDFC9EEDFC9EEDFC9557DB85880BA5880BA4F77B44F77B44C74B2557DB85880BA4F77B4557DB85880BA4F77B4557DB85880BA4F77B4557DB8",
            //Dome 7
            "FF0508FF0508DA0C13FF0508DA0C13A80307A80307DA0C13DA0C13FF0508DA0C13FF0508FF0508DA0C13A80307DA0C13DA0C13FF0508FF0508DA0C13A80307DA0C13FF0508DA0C13FF0508DA0C13A80307DA0C13FF0508DA0C13DA0C13931C4D622659931C4D931C4D622659B1182BB1182B622659622659622659931C4D931C4D622659931C4DB1182BB1182B622659622659931C4D931C4DB1182BB1182B622659931C4D622659931C4D931C4D622659931C4D622659B1182BB1182B622659931C4D931C4D622659931C4D622659B1182BB1182BB1182BB1182BB1182BB1182BB1182B3B21483B21483B21483F234D3F234D1A0F263B21483B21483F234D3B21483B21483F234D3B21483B21483F234D3B2148",
            //Dome 8 (#661, the mountains): an alpine early evening - a pale, faintly warm skyline under a
            //muted slate-blue zenith. It was a painted lilac-over-deep-violet dusk (skyline 9C6ECD, zenith
            //13053B) until the owner's playtest found the mountain sky "far too blue - it can lean blue";
            //twenty-four references of real high-mountain skies over snow (both local models) all drew the
            //same thing, a sky far paler and greyer than any painted dome, blue only high up and in the
            //shadowed snow. Generated the way domes 19 and 20 were, as colour-as-a-function-of-captured-
            //vertex-height (eight stops interpolated by the vertex's share of GEOMETRY's Y range, t = 0.5
            //being the horizon: (t=0.00,248,218,210), (0.22,240,222,218), (0.40,214,218,226),
            //(0.59,190,202,218), (0.74,132,160,196), (0.88,92,124,170), (0.97,74,106,156),
            //(1.00,70,100,150)). The bottom fifth is what the light rig reads as HorizonColor, so it is the
            //SUN's tint as well as the ground bounce - a faint rose, the alpenglow's, and deliberately near
            //white, because the first cut's peach turned the whole range to sandstone. The string is that
            //function's output; change the look in the formula and re-paste, never by hand-editing digits.
            "F3DCD7F4DCD6EDDDDBF3DCD7EDDDDBF7DBD3F7DBD3E8DDDDE8DDDDF8DAD2EDDDDBF3DCD7F4DCD6EDDDDBF7DBD3E8DDDDEDDDDBF3DCD7F4DCD6EDDDDBF7DBD3E8DDDDF4DCD6EDDDDBF3DCD7EDDDDBF7DBD3E8DDDDF4DCD6EDDDDBEDDDDBBDC9D97F9CC1BFCADABFCADA7F9CC1D4D9E1D4D9E18AA5C68AA5C67F9CC1BFCADABDC9D97F9CC1BFCADAD4D9E1D4D9E18AA5C67F9CC1BDC9D9BFCADAD4D9E1D4D9E17F9CC1BFCADA8AA5C6BFCADABDC9D97F9CC1BFCADA7F9CC1D4D9E1D4D9E18AA5C6BFCADABDC9D97F9CC1BFCADA7F9CC1D4D9E1D4D9E1D5D9E2D5D9E2D5D9E2D5D9E2D5D9E25979A76180AD6180AD4A6A9C4A6A9C4664965979A76180AD4A6A9C5979A76180AD4A6A9C5979A76180AD4A6A9C5979A7",
            //Dome 9
            "C1999AC1999A827493C1999A827493EBAA91EBAA91827493827493FFB189827493C1999AC1999A827493EBAA91827493827493C1999AC1999A827493EBAA91827493C1999A827493C1999A827493EBAA91827493C1999A827493827493343B54262D46343B54343B54262D465D5D7C5D5D7C262D46262D46262D46343B54343B54262D46343B545D5D7C5D5D7C262D46262D46343B54343B545D5D7C5D5D7C262D46343B54262D46343B54343B54262D46343B54262D465D5D7C5D5D7C262D46343B54343B54262D46343B54262D465D5D7C5D5D7C5D5D7C5D5D7C5D5D7C5D5D7C5D5D7C1D233B1D233B1D233B181C36181C36161C2F1D233B1D233B181C361D233B1D233B181C361D233B1D233B181C361D233B",
            //Dome 10
            "FDA55EFDA55EFD9070FDA55EFD9070FBAF54FBAF54FD9070FF8C79FD9E6EFD9070FDA55EFDA55EFD9070FBAF54FD9070FD9070FDA55EFDA55EFD9070FBAF54FD9070FDA55EFD9070FDA55EFD9070FBAF54FD9070FDA55EFD9070FD9070F97789E8608CF97789F97789E8608CFF8C79FF8C79E8608CE8608CE8608CF97789F97789E8608CF97789FF8C79FF8C79E8608CE8608CF97789F97789FF8C79FF8C79E8608CF97789E8608CF97789F97789E8608CF97789E8608CFF8C79FF8C79E8608CF97789F97789E8608CF97789E8608CFF8C79FF8C79FF8C79FF8C79FF8C79FF8C79FF8C79E2578AE2578AE2578AD45087D45087CF4B83E2578AE2578AD45087E2578AE2578AD45087E2578AE2578AD45087E2578A",
            //Dome 11
            "D8AF87D8AF87DDC8A8D8AF87DDC8A8B6795BB6795BDDC8A8DDC8A887564BDDC8A8D8AF87D8AF87DDC8A8B6795BDDC8A8DDC8A8D8AF87D8AF87DDC8A8B6795BDDC8A8D8AF87DDC8A8D8AF87DDC8A8B6795BDDC8A8D8AF87DDC8A8DDC8A8008EBD285282008EBD008EBD2852824FBCD14FBCD1285282285282285282008EBD008EBD285282008EBD4FBCD14FBCD1285282285282008EBD008EBD4FBCD14FBCD1285282008EBD285282008EBD008EBD285282008EBD2852824FBCD14FBCD1285282008EBD008EBD285282008EBD2852824FBCD14FBCD14FBCD14FBCD14FBCD14FBCD14FBCD123345E23345E23345E162A50162A50111F4223345E23345E162A5023345E23345E162A5023345E23345E162A5023345E",
            //Dome 12
            "DA5683DA5683A54280DA5683A54280F4606BF4606BA54280A54280FF805EA54280DA5683DA5683A54280F4606BA54280A54280DA5683DA5683A54280F4606BA54280DA5683A54280DA5683A54280F4606BA54280DA5683A54280A54280722F6D4B235B722F6D722F6D4B235B973F7C973F7C4B235B4B235B4B235B722F6D722F6D4B235B722F6D973F7C973F7C4B235B4B235B722F6D722F6D973F7C973F7C4B235B722F6D4B235B722F6D722F6D4B235B722F6D4B235B973F7C973F7C4B235B722F6D722F6D4B235B722F6D4B235B973F7C973F7C973F7C973F7C973F7C973F7C973F7C361A50361A50361A502A164B2A164B261649361A50361A502A164B361A50361A502A164B361A50361A502A164B361A50",
            //Dome 13
            "367575367575758E90367575758E90006E6E006E6E758E90758E90006B67758E90367575367575758E90006E6E758E90758E90367575367575758E90006E6E758E90367575758E90367575758E90006E6E758E90367575758E90758E90807EAC6E60B6807EAC807EAC6E60B67C8E977C8E976E60B66E60B66E60B6807EAC807EAC6E60B6807EAC7C8E977C8E976E60B66E60B6807EAC807EAC7C8E977C8E976E60B6807EAC6E60B6807EAC807EAC6E60B6807EAC6E60B67C8E977C8E976E60B6807EAC807EAC6E60B6807EAC6E60B67C8E977C8E977C8E977C8E977C8E977C8E977C8E976250B86250B86250B84431AF4431AF3826AC6250B86250B84431AF6250B86250B84431AF6250B86250B84431AF6250B8",
            //Dome 14 (#681, the savanna): a clear African afternoon - the gold sun and ground of the painted dome
            //kept exactly in its bottom fifth, a pale haze on the skyline, a deep blue zenith. It was "pale yellow
            //horizon under a green haze", and in the Game the savanna's open sky measured green (hue 152) where the
            //references of real savanna skies drew blue, hue 205-217 at saturation 0.35-0.83, with crisp cumulus.
            //Generated as dome 8 was (#661) - (0.000,237,177,105), (0.030,255,205,126), (0.103,251,221,156),
            //(0.136,251,221,156), (0.26,236,222,190), (0.41,226,226,214), (0.50,214,224,232), (0.59,170,200,228),
            //(0.72,112,160,212), (0.86,78,132,198), (1.00,60,112,184); the first four are the old palette's bottom
            //rings, so the rig's HorizonColor is unchanged. ⚠ No bluer: a cut that carried this blue down to t = 0.54
            //at a higher saturation came out violet in the Game (hue 235) - the tonemap turns a saturated blue
            //towards purple - and the stronger blue sky ambient turned the yellow grass green. Change the look in the
            //formula, never the digits.
            "FBDD9CFBDD9CEEDEB9FBDD9CEEDEB9FFCD7EFFCD7EEBDEC1EBDEC1EDB169EEDEB9FBDD9CFBDD9CEEDEB9FFCD7EEBDEC1EEDEB9FBDD9CFBDD9CEEDEB9FFCD7EEBDEC1FBDD9CEEDEB9FBDD9CEEDEB9FFCD7EEBDEC1FBDD9CEEDEB9EEDEB9A8C7E46799D0ACC9E4ACC9E46799D0E1E2D7E1E2D76F9FD46F9FD46799D0ACC9E4A8C7E46799D0ACC9E4E1E2D7E1E2D76F9FD46799D0A8C7E4ACC9E4E1E2D7E1E2D76799D0ACC9E46F9FD4ACC9E4A8C7E46799D0ACC9E46799D0E1E2D7E1E2D76F9FD4ACC9E4A8C7E46799D0ACC9E46799D0E1E2D7E1E2D7E2E2D5E2E2D5E2E2D5E2E2D5E2E2D5497FC24E83C64E83C64074BB4074BB3C70B8497FC24E83C64074BB497FC24E83C64074BB497FC24E83C64074BB497FC2",
            //Dome 15 (#1165, the forest): late twilight under the forest's overcast - a pale, nearly neutral strip at the
            //skyline under a blue-grey sky and a deep slate zenith. It was a painted violet skyline (shown at hue 275,
            //saturation 0.5) under an indigo-violet zenith that the overcast lid takes its tint from, and the owner: "the sky
            //at the horizon is very purple ... in reality the sky would not be so very purple". The references of real dusk
            //over a spruce forest (three local models, #1165) all drew an overcast lid in a cool, nearly neutral grey
            //(saturation 0.1-0.3, hue 210-235 in most) over a paler strip at the horizon, and none a saturated violet.
            //Generated as dome 14 was (#681), colour as a function of each captured vertex's height, t = 0.5 the horizon -
            //(just over 0.20,88,98,112), (0.28,91,101,114), (0.41,120,122,125), (0.59,84,95,110), (0.74,61,72,91), (0.88,45,56,77),
            //(0.97,38,48,67), (1.00,35,45,64) - and the bottom fifth (t <= 0.2) is one colour, (139,133,125). No part of it is
            //drawn above the ground: it is the light rig's HorizonColor, the sun's tint and the ground's bounce. Until #1285 it was
            //the oldest palette's teal (66,145,152), and it turned a white wind turbine azure, the island's stone olive and the
            //leaves a bright green; a warm grey of the teal's brightness, as the sea's dome 22 has. The zenith keeps the older
            //ones' brightness (the light from above, linear luminance 0.044), so the wood, the island and the balls are lit as
            //bright as before. The string is that function's output; change the look in the formula, never the digits.
            "8B857D8B857D5A64718B857D5A64718B857D8B857D5B65725B65728B857D5A64718B857D8B857D5A64718B857D5B65725A64718B857D8B857D5A64718B857D5B65728B857D5A64718B857D5A64718B857D5B65728B857D5A64715A6471535E6E3B465955606E55606E3B465977797D77797D404B5D404B5D3B465955606E535E6E3B465955606E77797D77797D404B5D3B4659535E6E55606E77797D77797D3B465955606E404B5D55606E535E6E3B465955606E3B465977797D77797D404B5D55606E535E6E3B465955606E3B465977797D77797D77797D77797D77797D77797D77797D2C364B2F3A4F2F3A4F263043263043232D402C364B2F3A4F2630432C364B2F3A4F2630432C364B2F3A4F2630432C364B",
            //Dome 16
            "E6C3A1E6C3A1BDC1B8E6C3A1BDC1B8FDAC60FDAC60BDC1B8BDC1B8FD9746BDC1B8E6C3A1E6C3A1BDC1B8FDAC60BDC1B8BDC1B8E6C3A1E6C3A1BDC1B8FDAC60BDC1B8E6C3A1BDC1B8E6C3A1BDC1B8FDAC60BDC1B8E6C3A1BDC1B8BDC1B80115360016360115360115360016361D6EA31D6EA30016360016360016360115360115360016360115361D6EA31D6EA30016360016360115360115361D6EA31D6EA30016360115360016360115360115360016360115360016361D6EA31D6EA30016360115360115360016360115360016361D6EA31D6EA31D6EA31D6EA31D6EA31D6EA31D6EA3010313010313010313000108000108000105010313010313000108010313010313000108010313010313000108010313",
            //Dome 17
            "E6D8C4E6D8C4BABFA5E6D8C4BABFA5E6AF89E6AF89BABFA5BABFA5F0C3AABABFA5E6D8C4E6D8C4BABFA5E6AF89BABFA5BABFA5E6D8C4E6D8C4BABFA5E6AF89BABFA5E6D8C4BABFA5E6D8C4BABFA5E6AF89BABFA5E6D8C4BABFA5BABFA54BA0990085874BA0994BA0990085879CBCAC9CBCAC0085870085870085874BA0994BA0990085874BA0999CBCAC9CBCAC0085870085874BA0994BA0999CBCAC9CBCAC0085874BA0990085874BA0994BA0990085874BA0990085879CBCAC9CBCAC0085874BA0994BA0990085874BA0990085879CBCAC9CBCAC9CBCAC9CBCAC9CBCAC9CBCAC9CBCAC008280008280008280007B7B007B7B01797B008280008280007B7B008280008280007B7B008280008280007B7B008280",
            //Dome 18
            "FD703BFD703BDD6E5BFD703BDD6E5BEF3D18EF3D18C36460DD6E5BCC210FDD6E5BFD703BFD703BDD6E5BEF3D18DD6E5BDD6E5BFD703BFD703BDD6E5BEF3D18DD6E5BFD703BDD6E5BFD703BDD6E5BEF3D18DD6E5BFD703BDD6E5BDD6E5B8557755B4F778557758557755B4F77C36460C364605B4F775B4F775B4F778557758557755B4F77855775C36460C364605B4F775B4F77855775855775C36460C364605B4F778557755B4F778557758557755B4F778557755B4F77C36460C364605B4F778557758557755B4F778557755B4F77C36460C36460C36460C36460C36460C36460C36460524D75524D75524D754248774248772D3660524D75524D75424877524D75524D75424877524D75524D75424877524D75",
            //Dome 19 (#277, Mars): bright dusty butterscotch-orange near the horizon and BELOW it, fading to
            //a paler, dimmer dusty rose-tan at the zenith - the opposite of every Earth dome's blue-zenith
            //Rayleigh falloff, per vertex COLOUR AS A FUNCTION OF ITS OWN CAPTURED HEIGHT rather than
            //hand-picked: this is the one palette in the table that was never painted by an artist, because
            //no .dae for it ever existed to paint (see the class doc). Computed once, off GEOMETRY's own Y
            //per vertex (five colour stops interpolated linearly by height: (t=0.00,255,182,118),
            //(0.20,240,168,108), (0.45,214,152,118), (0.75,176,138,128), (1.00,156,128,126), where t is the
            //vertex's own share of GEOMETRY's Y range) rather than authored by hand, and the string below is
            //that function's output, not a hand-typed palette. A change to the look belongs in that formula,
            //re-run and re-pasted here, not in hand edits to these hex digits.
            "F5AC6FF7AF71ECA56EF5AC6FECA56EFDB474FDB474E8A36FE8A36FFFB676ECA56EF5AC6FF7AF71ECA56EFDB474E8A36FECA56EF5AC6FF7AF71ECA56EFDB474E8A36FF7AF71ECA56EF5AC6FECA56EFDB474E8A36FF7AF71ECA56EECA56EC4917BAF8A80C5927BC5927BAF8A80DA9A75DA9A75B38B7FB38B7FAF8A80C5927BC4917BAF8A80C5927BDA9A75DA9A75B38B7FAF8A80C4917BC5927BDA9A75DA9A75AF8A80C5927BB38B7FC5927BC4917BAF8A80C5927BAF8A80DA9A75DA9A75B38B7FC5927BC4917BAF8A80C5927BAF8A80DA9A75DA9A75DB9B74DB9B74DB9B74DB9B74DB9B74A4847FA7857FA7857F9E817E9E817E9C807EA4847FA7857F9E817EA4847FA7857F9E817EA4847FA7857F9E817EA4847F",
            //Dome 20 (#219, high air above a storm): a deep blue zenith over a PALE BLUE-WHITE horizon —
            //the one thing none of the other nineteen has, and the storm scene proved it needs one rather
            //than assuming it. Every Earth-surface dome in the table warms towards its horizon, because
            //that is what haze at sea level does; at altitude the horizon goes paler and BLUER instead. It
            //matters because a terrain scene's distance fade must arrive at the dome's exact HorizonColor
            //to hide the grid's own edge, so the dome's horizon is also the colour every far surface ends
            //up — and under the warm-horizoned domes the storm's cloud deck photographed as desert dunes.
            //Generated the way dome 19 was, as colour-as-a-function-of-captured-vertex-height rather than
            //painted by eye (six stops interpolated by the vertex's share of GEOMETRY's Y range:
            //(t=0.00,224,236,245), (0.12,210,228,242), (0.32,168,201,231), (0.56,100,148,207),
            //(0.80,44,94,175), (1.00,16,48,126)); the string is that function's output. Change the look in
            //the formula and re-paste, never by hand-editing these digits.
            "CFE2F1D4E5F2B8D3EBCFE2F1B8D3EBDCEAF4DCEAF4B1CFE9B1CFE9E0ECF5B8D3EBCFE2F1D4E5F2B8D3EBDCEAF4B1CFE9B8D3EBCFE2F1D4E5F2B8D3EBDCEAF4B1CFE9D4E5F2B8D3EBCFE2F1B8D3EBDCEAF4B1CFE9D4E5F2B8D3EBB8D3EB5C8CCA3668B55E8ECC5E8ECC3668B58DB4DE8DB4DE3E6FB93E6FB93668B55E8ECC5C8CCA3668B55E8ECC8DB4DE8DB4DE3E6FB93668B55C8CCA5E8ECC8DB4DE8DB4DE3668B55E8ECC3E6FB95E8ECC5C8CCA3668B55E8ECC3668B58DB4DE8DB4DE3E6FB95E8ECC5C8CCA3668B55E8ECC3668B58DB4DE8DB4DE90B6DE90B6DE90B6DE90B6DE90B6DE1E4897234F9F234F9F14378514378510307E1E4897234F9F1437851E4897234F9F1437851E4897234F9F1437851E4897",
            //Dome 21 (#967, the outback): a clear inland afternoon - a deep blue zenith paling to a warm white skyline,
            //over a gold sun. Every one of the other twenty drew the outback garish (a teal, lilac, magenta or olive
            //sky over red ground) or flat, and the references of the real place (both local models, #967) all drew
            //this one: blue straight up, the colour leaving the sky towards a pale skyline that the far formations
            //stand dark against. Generated as dome 14 was (#681) - (0.000,240,168,100), (0.030,255,196,122),
            //(0.103,252,212,150), (0.136,252,214,154), (0.26,240,220,196), (0.41,230,226,220), (0.50,214,222,232),
            //(0.55,186,206,230), (0.62,140,178,222), (0.72,100,148,208), (0.84,70,120,192), (1.00,52,100,178).
            //The bottom fifth is the light rig's HorizonColor, so it is the SUN's tint: dome 14's gold a shade
            //warmer, the light the rock glows red-orange in. The string is that function's output; change the look
            //in the formula, never the digits.
            "FCD69AFCD496F2DBBEFCD69AF2DBBEFFC47AFFC47AEFDDC7EFDDC7F0A864F2DBBEFCD69AFCD496F2DBBEFFC47AEFDDC7F2DBBEFCD69AFCD496F2DBBEFFC47AEFDDC7FCD496F2DBBEFCD69AF2DBBEFFC47AEFDDC7FCD496F2DBBEF2DBBE9DBCE15B8BCBA2C0E2A2C0E25B8BCBE5E2DDE5E2DD6393D06393D05B8BCBA2C0E29DBCE15B8BCBA2C0E2E5E2DDE5E2DD6393D05B8BCB9DBCE1A2C0E2E5E2DDE5E2DD5B8BCBA2C0E26393D0A2C0E29DBCE15B8BCBA2C0E25B8BCBE5E2DDE5E2DD6393D0A2C0E29DBCE15B8BCBA2C0E25B8BCBE5E2DDE5E2DDE6E2DBE6E2DBE6E2DBE6E2DBE6E2DB4071BB4375BE4375BE3768B53768B53464B24071BB4375BE3768B54071BB4375BE3768B54071BB4375BE3768B54071BB",
            //Dome 22 (#1171, the sea): a dusk at sea under broken cloud - a pale, nearly neutral skyline, faintly warm, under a
            //grey-blue sky and a slate zenith. The sea stood under dome 13, whose saturated blue-violet zenith the water multiplies
            //and mirrors (the body came out blue 3.7 times the green), and the owner: "the sea and also the sky ... seem to me too
            //blue ... the sea is actually darker, especially when it is overcast". The references of a real sea at dusk under
            //broken cloud (three local models, #1171, from a low shore and from a cliff, towards the sun and away from it) all drew
            //a grey-blue sky (hue 205-228, saturation 0.1-0.15 in the top band), a warm strip only low by the sun, and slate water
            //(hue 200-220, saturation 0.1-0.3). Generated as dome 15 was (#1165), colour as a function of each captured vertex's
            //height, t = 0.5 the horizon - (0.000,112,102,92), (0.136,112,102,92), (0.243,132,122,113), (0.41,157,145,134),
            //(0.59,140,141,146), (0.72,106,115,129), (0.76,100,109,123), (0.86,88,96,110), (0.90,84,92,106), (0.97,78,86,100),
            //(1.00,75,83,97). The bottom fifth is the light rig's HorizonColor, so it is the SUN's tint (and the ground's bounce and
            //the far water's haze): a warm grey of dome 13's teal's brightness, which gives the sun back the warmth of the rig's own
            //radiance where 13's teal turned it green, at the strength it had. The zenith keeps 13's brightness within a tenth
            //(the light from above on the island and the balls), without its violet. The string is that function's output; change
            //the look in the formula, never the digits.
            "70665C70665C847A7170665C847A7170665C70665C897F75897F7570665C847A7170665C70665C847A7170665C897F75847A7170665C70665C847A7170665C897F7570665C847A7170665C847A7170665C897F7570665C847A71847A718B8C92646D7B8C8D928C8D92646D7B9D91869D9186697280697280646D7B8C8D928B8C92646D7B8C8D929D91869D9186697280646D7B8B8C928C8D929D91869D9186646D7B8C8D926972808C8D928B8C92646D7B8C8D92646D7B9D91869D91866972808C8D928B8C92646D7B8C8D92646D7B9D91869D91869C90869C90869C90869C90869C9086545C6A58606E58606E4E56644E56644B5361545C6A58606E4E5664545C6A58606E4E5664545C6A58606E4E5664545C6A",
        };

        //Where each sky's sun stands (issue #220's second pass): elevation above the horizon and azimuth from
        //+Z towards +X, in degrees. Until now one direction lit all eighteen, so a blood-red dusk and a bright
        //morning threw identical shadows; the palette is only two colours and never says where the light is.
        //The elevation is read off the palette itself - a lit zenith is a high sun, a lit horizon under a dark
        //zenith is a sun on its way out - and it is the half that carries the mood, since it is what decides
        //how much sun a horizontal surface gets at all.
        //
        //THE AZIMUTH IS SPREAD OVER THE WHOLE CIRCLE, and the reason is worth stating because the opposite
        //was tried first on a wrong picture of the camera: the gun's orbit is free 360 degrees
        //(EnsureOrbitAngleInBounds only WRAPS) and the camera stands behind the gun along its StandBearing,
        //so the camera's own azimuth sweeps the whole circle while a level is played. Every dome is therefore
        //seen front-lit, side-lit and backlit in the course of one level whatever azimuth it states - fencing
        //these into one half buys no safety at all, it only throws away half the variety. What the azimuth
        //does decide is which WORLD direction the light comes from (so shadows, the sea's glint and the
        //desert's sheen fall differently per dome) and what a level's OPENING frame looks like, the orbit
        //starting at +Z. Azimuth 180 puts a dome's sun dead ahead of that first view, which is how a sunset
        //dome gets framed against its own light; 0 puts it behind the player's shoulder.
        //
        //Elevation 35 / azimuth 40 is exactly the direction all eighteen used to share (BasicEffect's own key
        //light, -DefaultLighting.Light0Direction, decomposes to those two to the last digit), so that pair is
        //how a dome says "unchanged" - and it is what the sky-replacing scenes keep, having no dome to
        //read a sun off at all (SkyLightRig.DOMELESS_SUN_DIRECTION), unless they state a sun of their own (the Moon, the Big Top).
        //
        //A scene can stand a sun of its own under the dome it brings, height and bearing (StatedSun: the meadow's, the
        //desert's, the mountains' and the savanna's): what lights a scene is SunOver, never this table read directly.
        private static readonly (float Elevation, float Azimuth)[] SUNS =
        {
            (48f,   40f), //1  clear day: warm sand horizon under a deep blue zenith. The meadow stands it lower (SunOver)
            ( 6f,  168f), //2  fiery orange-red sunset into a violet zenith - opens on its own sun
            (12f, -140f), //3  pale pink dusk over navy
            ( 8f,  122f), //4  deep magenta twilight
            (16f,   15f), //5  vivid pink-magenta sky, lit to the top
            (22f, -115f), //6  a late desert afternoon (#681): amber sun under a thin warm haze and a pale blue sky. The
                          //   desert stands it lower, over its pyramids (SunOver)
            ( 4f, -160f), //7  blood red over a near-black violet - opens on its own sun
            (14f,  155f), //8  alpine early evening (#661): a pale skyline under a slate-blue zenith, the ridge
                          //   against its sun. The mountains stand it behind the cluster (SunOver)
            ( 9f,  -90f), //9  grey-mauve and slate: the blue hour after sunset
            (11f,  108f), //10 peach to rose, the whole sky still lit
            (55f,  -70f), //11 bright day: cyan sky over a sandy horizon
            (10f,  -35f), //12 rose-purple dusk
            (13f,  135f), //13 teal-grey horizon into indigo: cool twilight
            (30f,   95f), //14 a clear savanna afternoon (#681): gold sun under a blue sky. The savanna stands it
                          //   lower, on the cluster's edge (SunOver)
            (11f,  -55f), //15 the forest's late twilight (#1165): a pale skyline strip under a blue-grey sky, a slate zenith
            ( 4f,  180f), //16 near-black zenith over a cream lit horizon: the sun going down dead ahead
            (42f,   25f), //17 cream horizon, pale teal day
            ( 7f, -175f), //18 orange horizon under grey-violet - opens on its own sun
            (58f,   50f), //19 Mars (#277): a high, thin-aired midday sun over the dusty butterscotch sky
            (52f,  205f), //20 high air over a storm (#219): a high sun, and behind the opening view so the
                          //   turrets' near flanks are shaded and their crests catch the silver rim
            (21f, -125f), //21 the outback (#967): a gold afternoon sun low enough that the formations throw long
                          //   shadows, off to the left of the opening view so they fall across the plain towards it
            (13f,  135f), //22 the sea's dusk under broken cloud (#1171): dome 13's sun, where the sea's prologue climbs to it,
                          //   its glitter path is laid and the platforms, the lighthouse and the vessels were placed against it
        };
    }
}
