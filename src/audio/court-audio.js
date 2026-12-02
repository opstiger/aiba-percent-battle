(function(global){
  "use strict";

  const root="assets/aiba-audio/courts/";
  const beds={
    flowerCourt:["meadow-wind","meadow-birds"],
    walkingCastle:["castle-wind","castle-walk","castle-steam","castle-pasture"],
    rainforest:["forest-day","forest-night"],
    medCliff:["coast-surf"],lunarCrater:["moon-suit","lunar-space-static"]
  };
  const loopFiles=[...new Set(Object.values(beds).flat())];
  // Each one-shot bank has three independently edited takes in equal-length slots.
  const shots={
    "foot-asphalt":.5,"foot-wood":.5,"foot-grass":.5,"foot-forest":.5,"foot-moon":.5,
    "ball-hard":.5,"ball-soft":.5,"ball-moon-dust":.5,"ball-hand":.5,
    "player-effort":.8,"player-land":.5,"player-pant":.8,
    "player-exclaim-make":2,"player-exclaim-miss":2,
    "sideline-clap":2,"sideline-cheer":2,"sideline-rural-cheer":2,"arena-fan-shout":2
  };
  const courts={
    indoor:{foot:["foot-wood",.45,6200,1],voice:"arena",crowd:["arena-fan-shout",.50,5600,1]},
    flowerCourt:{foot:["foot-grass",.46,3600,1],ball:["ball-soft",.63,1150,.94],voice:"open",crowd:["sideline-rural-cheer",.34,2400,1]},
    walkingCastle:{foot:["foot-wood",.46,5700,.97],ball:["ball-hard",.62,3100,.92],voice:"open"},
    lunarCrater:{foot:["foot-moon",.52,1450,.82],ball:["ball-moon-dust",.46,580,.72],voice:"radio"},
    christmasEve:{foot:["foot-moon",.42,2750,1.08],ball:["ball-soft",.58,2050,.91],voice:"open"},
    rainforest:{foot:["foot-forest",.46,4350,.97],ball:["ball-soft",.57,1900,1.04],voice:"forest"},
    medCliff:{foot:["foot-asphalt",.56,5400,1.03],ball:["ball-hard",.78,5650,1],voice:"open",crowd:["sideline-cheer",.42,3200,1]}
  };
  const stateByContext=new WeakMap();
  function state(ac){
    if(!stateByContext.has(ac))stateByContext.set(ac,{
      files:new Map(),loops:new Map(),sources:new Set(),last:new Map(),played:{},preset:null
    });
    return stateByContext.get(ac);
  }
  const clamp=(x,lo,hi)=>Math.max(lo,Math.min(hi,x));
  function file(ac,key){
    const files=state(ac).files;
    if(files.has(key))return files.get(key);
    const clip={buffer:null};
    files.set(key,clip);
    clip.loading=fetch(root+key+".mp3",{cache:"force-cache"}).then(resp=>{
      if(!resp.ok)throw new Error("HTTP "+resp.status);
      return resp.arrayBuffer();
    }).then(data=>ac.decodeAudioData(data)).then(buffer=>{clip.buffer=buffer;return buffer;}).catch(error=>{
      // Let the current cue use its fallback and give a failed request time before trying again.
      console.warn("[aiBA court audio] "+key,error.message);
      clip.retryAt=Date.now()+15000;
      return null;
    });
    return clip;
  }
  function available(ac,key){
    const files=state(ac).files;
    if(files.get(key)?.retryAt<Date.now())files.delete(key);
    return file(ac,key).buffer;
  }
  function prepare(ac,preset){
    if(!ac)return;
    const st=state(ac),cfg=courts[preset];
    if(st.preset===preset)return;
    st.preset=preset;
    const bed=beds[preset]||[];
    // Long stereo buffers belong to the current court. Fading sources retain their own buffers.
    for(const key of loopFiles)if(!bed.includes(key))st.files.delete(key);
    for(const key of bed)file(ac,key);
    if(!cfg)return;
    for(const key of [cfg.foot[0],cfg.ball?.[0],cfg.crowd?.[0],"ball-hand","player-effort","player-land","player-pant","player-exclaim-make","player-exclaim-miss",(preset==="medCliff"||preset==="flowerCourt")?"sideline-clap":null]){
      if(key)file(ac,key);
    }
  }
  function syncLoops(ac,bus,levels,immediate){
    if(!ac||!bus)return;
    const at=ac.currentTime,active=state(ac).loops;
    for(const key of loopFiles){
      const level=levels[key]||0,old=active.get(key);
      if(level>0&&ac.state==="running"){
        if(old){
          if(old.level!==level){
            old.gain.gain.setTargetAtTime(level,at,.36);old.level=level;
          }
          continue;
        }
        const buffer=available(ac,key);
        if(!buffer)continue;
        const src=ac.createBufferSource(),gain=ac.createGain();
        src.buffer=buffer;src.loop=true;gain.gain.value=0;
        src.connect(gain);gain.connect(bus);src.start(at,Math.random()*buffer.duration);
        gain.gain.setTargetAtTime(level,at,.26);
        active.set(key,{src,gain,level});
      }else if(old){
        old.gain.gain.cancelScheduledValues(at);
        if(immediate)old.gain.gain.setValueAtTime(0,at);
        else old.gain.gain.setTargetAtTime(0,at,.11);
        old.src.stop(at+(immediate?0:.58));
        active.delete(key);
      }
    }
  }
  function levels(preset,live,meadow,night){
    const scale=live?1:.61;
    if(preset==="walkingCastle")return {
      /* 城堡高空风声白噪音增强，保持蒸汽低频克制 */
      "castle-wind":scale*.56,"castle-walk":scale*.42,"castle-steam":scale*.18,"castle-pasture":scale*.34
    };
    if(preset==="flowerCourt")return {
      "meadow-wind":scale*(.14+clamp(meadow.wind,0,1)*.24+meadow.rain*.11),
      "meadow-birds":scale*.36*(.66+.34*meadow.clear)*Math.max(0,1-meadow.rain*3.15)
    };
    if(preset==="rainforest")return {
      "forest-day":scale*.64*(1-night),"forest-night":scale*.74*night
    };
    if(preset==="medCliff")return {"coast-surf":scale*.54};
    if(preset==="lunarCrater")return {"moon-suit":scale*.34,"lunar-space-static":scale*.28};
    return {};
  }
  function spatial(event,listener){
    if(!event||!listener)return {pan:0,gain:1};
    const dx=event.x-listener.position.x,dz=event.z-listener.position.z;
    if(!Number.isFinite(dx)||!Number.isFinite(dz))return {pan:0,gain:1};
    const distance=Math.hypot(dx,dz),m=listener.matrixWorld.elements;
    return {pan:clamp((dx*m[0]+dz*m[2])/Math.max(5,distance),-.75,.75),gain:1/(1+Math.max(0,distance-3)*.04)};
  }
  function play(ac,bus,cfg,amount,event,listener,group){
    const [key,volume,cutoff,speed]=cfg;
    const buffer=available(ac,key);
    if(!buffer)return false;
    const st=state(ac),last=st.last.get(key),at=ac.currentTime;
    const index=last==null?Math.floor(Math.random()*3):(last+1+Math.floor(Math.random()*2))%3;
    const src=ac.createBufferSource(),filter=ac.createBiquadFilter(),gain=ac.createGain();
    const pos=spatial(event,listener),slot=shots[key],rate=speed*(.92+Math.random()*.16);
    src.buffer=buffer;src.playbackRate.value=rate;
    filter.type="lowpass";filter.frequency.value=cutoff;filter.Q.value=.32;
    gain.gain.value=volume*amount*pos.gain;
    src.connect(filter);filter.connect(gain);
    if(pos.pan&&ac.createStereoPanner){
      const pan=ac.createStereoPanner();pan.pan.value=pos.pan;gain.connect(pan);pan.connect(bus);
    }else gain.connect(bus);
    src.start(at,index*slot,slot);
    st.sources.add(src);src.onended=()=>st.sources.delete(src);
    st.last.set(key,index);st.played[group]={key,index,count:(st.played[group]?.count||0)+1};
    return true;
  }
  const voice=(preset)=>courts[preset]?.voice||"arena";
  function cue(ac,bus,preset,kind,amount,event,listener){
    const cfg=courts[preset];
    if(!cfg||ac?.state!=="running"||!bus)return false;
    if(kind==="ball"||kind==="foot"||kind==="crowd"){
      let take=cfg[kind];
      if(!take)return false;
      if(preset==="lunarCrater"&&(kind==="foot"||kind==="ball"))event=null;
      if(kind==="crowd"&&preset==="medCliff"&&amount<.8)take=["sideline-clap",.30,2900,1];
      if(kind==="crowd"&&preset==="flowerCourt"&&(amount<.8||!available(ac,take[0])))take=["sideline-clap",.35,2500,1];
      return play(ac,bus,take,amount,event,listener,kind);
    }
    if(kind==="catch"||kind==="pickup"||kind==="release"){
      const tune=kind==="release"?[.29,3850,1.2]:kind==="pickup"?[.39,2650,1]:[.62,3300,1.03];
      if(preset==="lunarCrater")tune[1]=1200;
      return play(ac,bus,["ball-hand",...tune],amount,event,listener,kind);
    }
    if(kind==="effort")return play(ac,bus,["player-effort",.56,preset==="lunarCrater"?2150:6300,1],amount,null,null,kind);
    if(kind==="land")return play(ac,bus,["player-land",.54,preset==="lunarCrater"?1600:5400,1],amount,event,listener,kind);
    if(kind==="pant")return play(ac,bus,["player-pant",.44,preset==="lunarCrater"?2200:5800,1],amount,null,null,kind);
    if(kind==="exclaimMake")return play(ac,bus,["player-exclaim-make",.52,preset==="lunarCrater"?2100:6400,1],amount,null,null,kind);
    if(kind==="exclaimMiss")return play(ac,bus,["player-exclaim-miss",.48,preset==="lunarCrater"?2100:6400,1],amount,null,null,kind);
    return false;
  }
  function stopCues(ac){
    if(!ac)return;
    const sources=state(ac).sources;
    for(const source of sources)source.stop();
    sources.clear();
  }
  function debug(ac){
    if(!ac)return {loops:[],decoded:[],cues:{}};
    const st=state(ac);
    return {loops:Array.from(st.loops.keys()),decoded:Array.from(st.files).filter(([,v])=>v.buffer).map(([k])=>k),cues:st.played};
  }
  global.AIBACourtAudio=Object.freeze({prepare,syncLoops,levels,cue,stopCues,voice,debug});
})(window);
