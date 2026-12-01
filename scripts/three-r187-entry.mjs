import * as Three from "three";
import { GLTFLoader } from "three/addons/loaders/GLTFLoader.js";
import { GTAOPass } from "three/addons/postprocessing/GTAOPass.js";

// The venues were authored with hex colors in the legacy working space.
Three.ColorManagement.enabled = false;

// Preserve the authored light levels and distance falloff. Venue shaders
// also read the unscaled light values directly for air, grass and rim light.
Three.ShaderChunk.lights_pars_begin = Three.ShaderChunk.lights_pars_begin
  .replace("vec3 irradiance = ambientLightColor;", "vec3 irradiance = ambientLightColor * PI;")
  .replace("mix( hemiLight.groundColor, hemiLight.skyColor, hemiDiffuseWeight );",
           "mix( hemiLight.groundColor, hemiLight.skyColor, hemiDiffuseWeight ) * PI;")
  .replace("light.color = directionalLight.color;", "light.color = directionalLight.color * PI;")
  .replace("light.color = pointLight.color;", "light.color = pointLight.color * PI;")
  .replace("light.color = spotLight.color * spotAttenuation;", "light.color = spotLight.color * spotAttenuation * PI;")
  .replace(/float getDistanceAttenuation\([\s\S]*?\n\}/, `float getDistanceAttenuation( const in float lightDistance, const in float cutoffDistance, const in float decayExponent ) {
    if ( cutoffDistance > 0.0 && decayExponent > 0.0 ) {
      return pow( clamp( 1.0 - lightDistance / cutoffDistance, 0.0, 1.0 ), decayExponent );
    }
    return 1.0;
  }`);

const engine = { ...Three, GLTFLoader, GTAOPass };
if (typeof module === "object" && module.exports) module.exports = engine;
else globalThis.THREE = engine;
