using UnityEngine;
using UnityEngine.Serialization;

/// <summary>Propriedades compartilhadas, sem estado de simulação.</summary>
[CreateAssetMenu(fileName="Liquid", menuName="Scriptable Objects/Liquid")]
public class Liquid : ScriptableObject
{
    [Header("Identification")]
    [Tooltip("Nome para apresentação.")] public string liquidName;
    [Tooltip("Identificador do tipo.")] public string id;

    [Header("Physical Properties")]
    [Min(0), Tooltip("Densidade em kg/m³.")] public float density = 1000;
    [FormerlySerializedAs("resistance"), Min(0), Tooltip("Taxa linear em 1/s.")] public float linearResistance = 1;
    [Min(0), Tooltip("Taxa quadrática em 1/m.")] public float quadraticResistance;

    [Header("Surface Properties")]
    [Min(0), Tooltip("Rigidez de retorno superficial em 1/s².")] public float surfaceTension = 1;
    [Min(0), Tooltip("Amortecimento da onda em 1/s.")] public float waveDamping = 1;
    [Header("Superfície visual")]
    [Tooltip("Cor da superfície. Alpha multiplica a opacidade.")] public Color baseColor = new(0.08f,0.47f,0.65f,1);
    [Range(0,1), Tooltip("Opacidade da superfície.")] public float surfaceOpacity = .32f;
    [Tooltip("Reflexo aproximado do ambiente.")] public bool enableReflection = true;
    [Min(0), Tooltip("Ganho do reflexo Fresnel.")] public float reflectionIntensity = .7f;
    [Min(0), Tooltip("Brilho da luz principal.")] public float specularIntensity = .9f;
    [Tooltip("Desvio da imagem opaca da câmera.")] public bool enableRefraction;
    [Range(0,.1f), Tooltip("Desvio em coordenadas de tela.")] public float refractionIntensity = .025f;

    [Header("Ondulações visuais")]
    [Tooltip("Deslocamento apenas na GPU.")] public bool enableVisualWaves = true;
    [Min(0), Tooltip("Altura máxima em metros.")] public float waveAmplitude = .07f;
    [Min(0), Tooltip("Frequência das ondulações mais curtas em ciclos por metro. As demais são mais longas.")] public float waveFrequency = .19f;
    [Min(0), Tooltip("Velocidade da onda principal em m/s.")] public float waveSpeed = .65f;
    [Tooltip("Direção global XZ. Zero usa +X.")] public Vector2 waveDirection = new(1,.4f);
    [Min(0), Tooltip("Ganho da inclinação das normais.")] public float normalStrength = 1.6f;

    [Header("Iluminação e transmissão")]
    [Tooltip("Atenuar fragmentos submersos pela profundidade.")] public bool enableDepthDarkening = true;
    [Min(0), Tooltip("Atenuação vertical em 1/m.")] public float depthDarkening = .02f;
    [Range(0,1), Tooltip("Mínimo do fator vertical antes da absorção.")] public float minimumLight = .02f;
    [Tooltip("Atenuar luz pelo caminho dentro do líquido.")] public bool enableLightAbsorption = true;
    [Min(0), Tooltip("Absorção em 1/m.")] public float lightAbsorption = .05f;
    [Tooltip("Misturar neblina pela distância atravessada.")] public bool enableUnderwaterFog = true;
    [Tooltip("Cor RGB da neblina.")] public Color underwaterFogColor = new(.07f,.33f,.42f,1);
    [Min(0), Tooltip("Densidade óptica em 1/m.")] public float underwaterFogDensity = .035f;
    [Tooltip("Tonalizar a imagem através do líquido.")] public bool enableWaterTint = true;
    [Tooltip("Cor RGB adicionada gradualmente.")] public Color waterTint = new(.07f,.53f,.62f,1);
    [Range(0,1), Tooltip("Mistura máxima da tonalidade.")] public float waterTintIntensity = .09f;

    internal static float NonNegative(float x) => float.IsFinite(x) ? Mathf.Max(0,x) : 0;
    internal static Vector3 Finite(Vector3 v) => float.IsFinite(v.sqrMagnitude) ? v : Vector3.zero;

    private void OnEnable() => OnValidate();
    private void OnValidate()
    {
        density = NonNegative(density);
        linearResistance = NonNegative(linearResistance);
        quadraticResistance = NonNegative(quadraticResistance);
        surfaceTension = NonNegative(surfaceTension);
        waveDamping = NonNegative(waveDamping);
        ValidateVisuals();
    }

    internal void ValidateVisuals()
    {
        surfaceOpacity = Mathf.Clamp01(NonNegative(surfaceOpacity));
        reflectionIntensity = NonNegative(reflectionIntensity);
        specularIntensity = NonNegative(specularIntensity);
        refractionIntensity = Mathf.Min(.1f,NonNegative(refractionIntensity));
        waveAmplitude = NonNegative(waveAmplitude);
        waveFrequency = NonNegative(waveFrequency);
        waveSpeed = NonNegative(waveSpeed);
        if (!float.IsFinite(waveDirection.sqrMagnitude) || waveDirection.sqrMagnitude < 1e-8f)
            waveDirection = Vector2.right;
        normalStrength = NonNegative(normalStrength);
        depthDarkening = NonNegative(depthDarkening);
        minimumLight = Mathf.Clamp01(NonNegative(minimumLight));
        lightAbsorption = NonNegative(lightAbsorption);
        underwaterFogDensity = NonNegative(underwaterFogDensity);
        waterTintIntensity = Mathf.Clamp01(NonNegative(waterTintIntensity));
        for (int i=0;i<4;i++)
        {
            baseColor[i]=Mathf.Clamp01(NonNegative(baseColor[i]));
            underwaterFogColor[i]=Mathf.Clamp01(NonNegative(underwaterFogColor[i]));
            waterTint[i]=Mathf.Clamp01(NonNegative(waterTint[i]));
        }
    }
}
