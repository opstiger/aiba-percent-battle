/* Progressive court lifecycle: reset a run without rebuilding the whole venue. */
(function(global){
  "use strict";

  function resetFlowerLayer(layer){
    if(!layer)return;
    layer.target=0;
    if(Array.isArray(layer.data))layer.data.forEach(item=>{item.grow=0;});
    for(const mesh of layer.meshes)mesh.count=0;
  }

  function resetFlower(){
    const state=environmentRoot&&environmentRoot.userData&&environmentRoot.userData.flowerState;
    if(!state)return false;
    state.revealProgress=0;state.visualProgress=0;state.visualVel=0;state.pulse=0;state.visible=0;state.structureVisible=0;state.elapsed=0;
    resetFlowerLayer(state.ground);resetFlowerLayer(state.structure);
    state.petalMat.emissiveIntensity=.038;
    state.coreMat.emissiveIntensity=.025;
    const place=environmentRoot.userData.placeState;
    if(place?.meadow){
      AIBAMeadowWeather.reset(place.meadow);
      state.wind=0;
      AIBAWorldWonders.update(place);
    }
    document.documentElement.dataset.flowerCount="0";
    document.documentElement.dataset.flowerGround="0";
    document.documentElement.dataset.flowerStructure="0";
    document.documentElement.dataset.weedCount=String(state.weedTotal||0);
    return true;
  }

  function resetBeach(){
    const place=environmentRoot&&environmentRoot.userData&&environmentRoot.userData.placeState;
    if(place&&place.name==="beachSunset"){
      place.beachProgress=0;place.beachProgressVel=0;place.celebrateTimer=0;
      if(window.AIBAWorldPlaces)AIBAWorldPlaces.update(0,0);
      document.documentElement.dataset.environmentPhase="golden";
      if(!(environmentRoot&&environmentRoot.userData&&environmentRoot.userData.beachState))return true;
    }
    const state=environmentRoot&&environmentRoot.userData&&environmentRoot.userData.beachState;
    if(!state)return false;
    state.time=0;state.finalBoost=0;state.nextGull=6;
    if(Array.isArray(state.gulls)){
      state.gulls.forEach(gull=>environmentRoot.remove(gull));
      state.gulls.length=0;
    }
    if(Array.isArray(state.waves))state.waves.forEach((wave,i)=>{wave.position.z=-23-i*3.7;});
    updateBeachSunset(0,0);
    document.documentElement.dataset.environmentPhase="golden";
    return true;
  }

  function resetRainforest(){
    const place=environmentRoot&&environmentRoot.userData&&environmentRoot.userData.placeState;
    if(!place||!place.rainforest)return false;
    if(window.AIBARainforest&&typeof AIBARainforest.reset==="function")AIBARainforest.reset(place);
    document.documentElement.dataset.environmentPhase="afternoon";
    return true;
  }

  function resetLunar(){
    const place=environmentRoot&&environmentRoot.userData&&environmentRoot.userData.placeState;
    if(!place||!place.wonder||place.wonder.kind!=="lunar")return false;
    if(window.AIBAWorldWonders&&typeof AIBAWorldWonders.resetLunar==="function")AIBAWorldWonders.resetLunar(place);
    document.documentElement.dataset.environmentPhase="apolloDay";
    return true;
  }

  function resetForRun(){
    const preset=SCENE_PRESETS[currentScenePreset];
    if(!preset)return true;
    if(currentScenePreset==="outdoorSunny"){
      const place=environmentRoot&&environmentRoot.userData&&environmentRoot.userData.placeState;
      if(place&&place.name==="outdoorSunny"){
        place.viceProgress=0;place.viceProgressVel=0;place.celebrateTimer=0;
        if(window.AIBAWorldPlaces)AIBAWorldPlaces.update(0,0);
        document.documentElement.dataset.environmentPhase="tropical";
      }
      environmentRoot.userData.progress=0;
      return true;
    }
    if(preset.progression==="none")return true;
    let reset=false;
    if(preset.progression==="flowerBloom")reset=resetFlower();
    else if(preset.progression==="sunsetToNight")reset=resetBeach();
    else if(preset.progression==="rainforestNight")reset=resetRainforest();
    else if(preset.progression==="lunarEclipse")reset=resetLunar();
    else if(preset.progression==="christmasNight")reset=window.AIBAChristmasCourt?.reset(environmentRoot.userData.placeState);
    if(!reset){applyScenePreset(currentScenePreset,{persist:false});return false;}
    environmentRoot.userData.progress=0;
    return true;
  }

  global.AIBASceneLifecycle=Object.freeze({resetForRun,resetFlower,resetBeach});
})(window);
