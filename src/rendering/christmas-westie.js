/* A sideline visitor. Its private random stream never feeds shot outcomes. */
(function(global){
  "use strict";
  const {clamp,lerp,smoothstep}=THREE.MathUtils,tau=Math.PI*2;
  const vec=(x=0,y=0,z=0)=>new THREE.Vector3(x,y,z);
  const routes=[
    [[-9.2,-18.1],[-7.5,-16.3],[-6.35,-13.5],[-4.15,-9.35]],
    [[11.8,-16.3],[9.25,-14.85],[7.15,-12.5],[4.3,-9.95]],
    [[-12.25,1.10],[-10.7,.54],[-8.7,-.11],[-7.5,-1.72]]
  ];
  const bushes=routes.flatMap(([p],i)=>[
    [p[0]+.10,p[1]+.27,1.23+i*.13,i*1.31,.99],
    [p[0]-.47,p[1]-.18,.91+i*.09,i*.92+.58,1.08]
  ]);
  const legLabels=["FL","FR","HL","HR"];
  let file;

  function canFollowBall(ball){
    if(!ball?.mesh.visible||ball.cosmic||ball===hero.b||ball._westiePushed)return false;
    const p=ball.mesh.position;
    if(Math.abs(p.x)>COURT.halfWidth+2||p.z<COURT.nearBaseline-.7||p.z>COURT.playMaxZ+1)return false;
    if(ball.phase==="path")return ball.t>=ball.decidedAt&&(ball.made||!ball.willMake)&&ball.t<ball.endT;
    return ball.phase==="roll"||ball.phase==="fall"||ball.phase==="free";
  }
  function isLoose(ball){return canFollowBall(ball)&&ball.bounces>0;}
  function nextLanding(ball,horizon=.4){
    if(ball.phase!=="path")return null;
    const start=ball.pathT0||0,limit=ball.t+horizon;
    for(let i=ball.evi;i<ball.events.length;i++){
      const e=ball.events[i];
      if(start+e.t>limit)return null;
      if(e.type==="floor")return e;
    }
    return null;
  }
  function chaseable(ball){
    return isLoose(ball)||(canFollowBall(ball)&&ball.mesh.position.y<1.25&&nextLanding(ball));
  }

  // White underfur scatters skylight between the painted strands. Using the actual
  // scene lights keeps the fill in step with snowstorms and the transition to night.
  function softenCoatLight(shader){
    const end="#include <lights_fragment_end>";
    shader.fragmentShader=shader.fragmentShader.replace(end,end+`
      vec3 coatSky = ambientLightColor;
      #if NUM_HEMI_LIGHTS > 0
        coatSky += hemisphereLights[0].skyColor;
      #endif
      reflectedLight.indirectDiffuse += 0.62 * coatSky * BRDF_Lambert(material.diffuseColor);
    `);
  }

  async function load(state,isCurrent){
    if(!THREE.GLTFLoader)return;
    if(!file)file=fetch("assets/christmas/coy-westie.glb?v=2").then(res=>{
      if(!res.ok)throw Error("HTTP "+res.status);
      return res.arrayBuffer();
    }).catch(error=>{file=null;throw error;});
    try{
      const data=await file;
      if(!isCurrent())return;
      const {scene:root}=await new THREE.GLTFLoader().parseAsync(data,"");
      if(!isCurrent()){disposeEnvironmentRoot(root);return;}
      const named=name=>root.getObjectByName(name);
      const body=named("WestieBody"),head=named("WestieHead"),fur=[];
      const legs=legLabels.map((name,i)=>({
        hip:named("Leg"+name),knee:named("Knee"+name),paw:named("Paw"+name),rear:i>1,side:i%2?1:-1
      }));
      const dog={root,body,head,legs,tail:named("WestieTail"),jaw:named("WestieJaw"),scarf:named("WestieScarf"),nose:named("WestieNose"),
        ears:["EarL","EarR"].map(named),eyes:["EyeL","EyeR"].map(named),fur,
        routes:routes.map(points=>curve(points.map(([x,z])=>vec(x,0,z)))),
        p:vec(),direction:vec(),goal:vec(),normal:vec(),look:vec(),
        elapsed:0,stateTime:0,phase:0,speed:0,yaw:0,lie:0,headPitch:0,headYaw:0,energy:0
      };
      root.name="christmasWestie";
      const partSeed=mulberry32(34078);
      root.traverse(part=>{
        if(!part.isMesh)return;
        if(part.material.isMeshStandardMaterial&&/^(brush_|Pearl white roots)/.test(part.material.name)){
          part.material.onBeforeCompile=softenCoatLight;
        }
        const keys=part.morphTargetDictionary;
        if(keys?.Breeze!==undefined&&keys.Stride!==undefined){
          part.frustumCulled=false;
          fur.push({mesh:part,breeze:keys.Breeze,stride:keys.Stride,offset:partSeed()*tau});
        }
        part.castShadow=!state.mobile&&!keys;part.receiveShadow=true;
      });
      for(const leg of legs)leg.x=leg.hip.position.x;
      dog.random=mulberry32((Math.random()*0xffffffff)>>>0);
      state.root.add(root);state.dog=dog;reset(dog);
    }catch(error){console.warn("[Christmas court] Westie:",error.message);}
  }

  function curve(points){return new THREE.CatmullRomCurve3(points);}
  function range(dog,min,max){return lerp(min,max,dog.random());}
  function setAction(dog,action,duration){
    dog.action=action;dog.stateTime=0;dog.duration=duration;
    dog.root.userData.action=action;
  }
  function reset(dog){
    if(!dog)return;
    dog.root.visible=false;dog.elapsed=dog.phase=dog.speed=dog.lie=0;dog.target=null;dog.lastRoute=-1;
    dog.choices=0;dog.headPitch=dog.headYaw=0;dog.lastPuff=-1;dog.hintAt=-10;dog.crossAt=8;dog.energy=0;
    setAction(dog,"hidden",range(dog,4,9));
  }
  function follow(dog,action,path,speed){
    dog.path=path;
    setAction(dog,action,path.getLength()/speed);
  }
  function emerge(dog){
    const slot=dog.lastRoute<0?Math.floor(dog.random()*routes.length):
      (dog.lastRoute+1+Math.floor(dog.random()*(routes.length-1)))%routes.length;
    dog.lastRoute=slot;dog.root.userData.route=slot;
    const path=dog.routes[slot];
    path.getPoint(0,dog.p);path.getTangent(0,dog.direction);
    dog.yaw=Math.atan2(dog.direction.x,dog.direction.z);
    dog.root.visible=true;dog.speed=0;
    follow(dog,"run",path,range(dog,2.15,2.65));
    dog.choices=0;dog.crossAt=dog.elapsed+range(dog,4,9);
  }
  function idle(dog){
    const option=dog.choices++===0?"idle":["sniff","lie","bored","idle"][Math.floor(dog.random()*4)];
    setAction(dog,option,option==="lie"?range(dog,3.1,5.2):range(dog,1.3,3.6));
  }
  function walk(dog){
    const far=dog.lastRoute===1?1:-1,origin=dog.routes[dog.lastRoute].getPoint(1);
    const end=vec(clamp(origin.x+range(dog,-1.8,1.8),-8.2,8.15),0,clamp(origin.z+range(dog,-.65,2.1),-10.4,-.2));
    const mid=dog.p.clone().lerp(end,.56);mid.x+=far*.23;
    follow(dog,"walk",curve([dog.p.clone(),mid,end]),range(dog,.94,1.26));
  }
  function leave(dog){
    const route=dog.routes[dog.lastRoute];
    follow(dog,"return",curve([dog.p.clone(),route.getPoint(.92),route.getPoint(.52),route.getPoint(0)]),2.2);
  }
  function shootingLane(){
    const p=P.pos,dx=HOOP.x-p.x,dz=HOOP.z-p.z,length=Math.hypot(dx,dz);
    return length>.8?{p,dx:dx/length,dz:dz/length}:null;
  }
  function cross(dog,lane){
    const {p,dx,dz}=lane;
    const side=Math.sign((dog.p.x-p.x)*dz-(dog.p.z-p.z)*dx)||1;
    const point=(ahead,across)=>vec(p.x+dx*ahead+dz*across,0,p.z+dz*ahead-dx*across);
    dog.goal.copy(point(1.03,side*.98));
    dog.crossEnd=point(1.15,-side*1.25);
    setAction(dog,"approach",3.7);
  }
  function blocksPractice(){
    const dog=environmentRoot.userData.placeState?.christmas?.dog;
    if(!G.practice||!dog?.root.visible||dog.action!=="cross")return false;
    const lane=shootingLane();
    if(!lane)return false;
    const x=dog.p.x-lane.p.x,z=dog.p.z-lane.p.z,depth=x*lane.dx+z*lane.dz;
    if(depth<.53||depth>1.46||Math.abs(x*lane.dz-z*lane.dx)>.33)return false;
    if(dog.elapsed-dog.hintAt>.8){
      dog.hintAt=dog.elapsed;
      toast("🐾 等西高地跑过再投","#ffe1ae");
    }
    return true;
  }
  function pickBall(dog){
    let chosen=null,best=Infinity;
    for(const ball of balls){
      if(!chaseable(ball))continue;
      const p=ball.mesh.position,dist=Math.hypot(p.x-dog.p.x,p.z-dog.p.z);
      const remaining=ball.phase==="path"?ball.endT-ball.t:ball.life;
      if(dist>6.4||dist/3.55>remaining+.18||dist>=best)continue;
      if(Math.hypot(p.x-P.pos.x,p.z-P.pos.z)<1.0)continue;
      chosen=ball;best=dist;
    }
    return chosen;
  }
  function steer(dog,x,z,speed,dt){
    const dx=x-dog.p.x,dz=z-dog.p.z,dist=Math.hypot(dx,dz);
    if(dist<1e-4){dog.speed=0;return dist;}
    dog.direction.set(dx/dist,0,dz/dist);
    dog.speed=Math.min(speed,Math.max(.26,dist*5));
    dog.p.addScaledVector(dog.direction,Math.min(dist,dog.speed*dt));
    return dist;
  }
  function trackBall(dog,dt){
    const ball=dog.target;
    if(dog.action==="nudge"&&dog.bumped){
      if(dog.stateTime>=dog.duration){dog.target=null;setAction(dog,"curious",1.05);}
      return;
    }
    if(!chaseable(ball)){dog.target=null;idle(dog);return;}
    const p=ball.mesh.position,landing=nextLanding(ball,.32);
    const aim=dog.action==="chase"&&landing&&p.y>.205?landing:p;
    const x=aim.x-dog.p.x,z=aim.z-dog.p.z,d=Math.hypot(x,z);
    const away=dog.normal.set(x,0,z);
    if(d<.001)away.set(Math.sin(dog.yaw),0,Math.cos(dog.yaw));
    away.normalize();
    if(dog.action==="chase"){
      steer(dog,aim.x-away.x*.265,aim.z-away.z*.265,3.55,dt);
      const landingSoon=landing&&(ball.pathT0||0)+landing.t-ball.t<.26;
      if(d<.40&&(p.y<.34||landingSoon)){setAction(dog,"nudge",.53);dog.bumped=false;}
      return;
    }
    steer(dog,p.x-away.x*.245,p.z-away.z*.245,.70,dt);
    if(dog.stateTime>=.105&&dog.stateTime<.43&&d<.39&&p.y<.28&&dog.nose.getWorldPosition(dog.look).distanceTo(p)<.235){
      dog.bumped=rollLooseBallByWestie(ball,away.x,away.z);
    }
    if(dog.stateTime>=dog.duration){dog.target=null;setAction(dog,"sniff",1.05);}
  }

  function advance(dog,dt,play){
    dog.elapsed+=dt;dog.stateTime+=dt;dog.speed=0;
    const action=dog.action,due=dog.stateTime>=dog.duration;
    if(action==="hidden"){if(due)emerge(dog);return;}
    if(action==="chase"||action==="nudge"){
      if(!play||(due&&action==="chase")){dog.target=null;idle(dog);}else trackBall(dog,dt);
      return;
    }
    if(action==="approach"){
      if(!play||G.moving||due){dog.crossAt=dog.elapsed+12;idle(dog);return;}
      if(steer(dog,dog.goal.x,dog.goal.z,2.65,dt)<.12){
        const middle=dog.p.clone().lerp(dog.crossEnd,.52);
        follow(dog,"cross",curve([dog.p.clone(),middle,dog.crossEnd]),1.90);
      }
      return;
    }
    if(action==="run"||action==="walk"||action==="return"||action==="cross"){
      const t=clamp(dog.stateTime/dog.duration,0,1);
      // Exit and entry stay under cover. On exposed paths, decelerate smoothly at the end.
      const u=action==="cross"?t:t+.17*t*(1-t);
      dog.path.getPointAt(u,dog.goal);dog.path.getTangentAt(u,dog.direction);
      dog.speed=dt>0?dog.p.distanceTo(dog.goal)/dt:0;dog.p.copy(dog.goal);
      if(!due)return;
      if(action==="return"){
        dog.root.visible=false;setAction(dog,"hidden",range(dog,10,24));return;
      }
      if(action==="cross")dog.crossAt=dog.elapsed+range(dog,19,32);
      idle(dog);return;
    }
    if(play&&dog.lie<.28&&dog.stateTime>.25){
      const target=pickBall(dog);
      if(target){dog.target=target;setAction(dog,"chase",2.6);return;}
    }
    if(!due)return;
    if(dog.choices>=6){leave(dog);return;}
    const lane=play&&G.canShoot&&!G.charging&&!G.moving&&dog.elapsed>dog.crossAt&&shootingLane();
    if(lane&&dog.p.distanceTo(lane.p)<9.7&&(G.practice||dog.random()<.48)){cross(dog,lane);return;}
    if(dog.choices%2===0){walk(dog);return;}
    idle(dog);
  }

  // Sagittal two-joint solve. In stance the paw travels backward at the root's speed.
  function poseLeg(leg,height,z,lie,bodyPitch){
    const upper=.083,lower=.076;
    const drop=Math.max(.013,height),d=clamp(Math.hypot(drop,z),.024,upper+lower-.001);
    const bend=Math.acos(clamp((upper*upper+d*d-lower*lower)/(2*upper*d),-1,1));
    const knee=Math.PI-Math.acos(clamp((upper*upper+lower*lower-d*d)/(2*upper*lower),-1,1));
    const sign=leg.rear?1:-1;
    leg.hip.rotation.x=-Math.atan2(z,drop)-sign*bend-bodyPitch;
    leg.knee.rotation.x=sign*knee;
    leg.hip.position.x=leg.x+lie*.014*leg.side;
    leg.hip.rotation.z=lie*.17*leg.side;
    leg.paw.rotation.x=-leg.hip.rotation.x-leg.knee.rotation.x-bodyPitch;
  }
  function pose(dog,state,dt,groundY,puff){
    if(!dog.root.visible)return;
    const a=dog.action,t=dog.stateTime,p=dog.p,ground=groundY(p.x,p.z);
    const isMoving=dog.speed>.08,wanted=clamp(dog.speed,0,3.75);
    dog.energy=lerp(dog.energy,wanted,1-Math.exp(-dt*8.5));
    const pace=dog.energy,run=smoothstep(pace,1.5,2.8),loco=smoothstep(pace,0,.72);
    const lie=a==="lie"||a==="bored"&&t>.72;
    dog.lie=lerp(dog.lie,lie?1:0,1-Math.exp(-dt*6.4));
    const flat=dog.lie,f=lerp(2.2,5.8,run);
    if(isMoving&&wanted<5){
      const yaw=Math.atan2(dog.direction.x,dog.direction.z);
      dog.yaw+=Math.atan2(Math.sin(yaw-dog.yaw),Math.cos(yaw-dog.yaw))*(1-Math.exp(-dt*12));
    }
    dog.phase+=dt*f*loco;
    const step=dog.phase*tau,bob=(.003+run*.012)*loco*(.55-.45*Math.cos(step*2));
    dog.root.position.set(p.x,ground+.003,p.z);
    dog.root.rotation.set(0,dog.yaw,0);
    dog.body.position.y=-flat*.101+loco*.004+bob+Math.sin(dog.elapsed*4.5)*.0018;
    dog.body.rotation.x=-flat*.02+run*.063*Math.sin(step*2);
    dog.body.rotation.z=loco*(1-run*.56)*.028*Math.sin(step);
    const nose=a==="nudge"?smoothstep(t,.02,.18)*(1-smoothstep(t,.27,.50)):0;
    const scent=a==="sniff"?smoothstep(t,0,.41):0;
    const pitch=flat*.16+scent*.73+nose*1.07+(a==="chase"?.43:0)-loco*.09*Math.sin(step*2);
    const scan=a==="curious"?.34:a==="bored"?.23:.14;
    dog.headPitch=lerp(dog.headPitch,pitch,1-Math.exp(-dt*12));
    dog.headYaw=lerp(dog.headYaw,Math.sin(dog.elapsed*2.15)*scan*(1-loco)*(1-nose),1-Math.exp(-dt*9));
    dog.head.rotation.set(dog.headPitch,dog.headYaw,.08*Math.sin(dog.elapsed*2.4)*(1-loco)*(1-nose),"YXZ");
    const yawn=a==="bored"?smoothstep(t,.22,.55)*(1-smoothstep(t,.81,1.43)):0;
    dog.jaw.rotation.x=(run*.19+yawn*.63+Math.max(0,Math.sin(dog.elapsed*9))*.065*loco)*(1-nose*.9);
    const blinking=(dog.elapsed+(dog.lastRoute+1)*.71)%4.83;
    const lids=1-.93*smoothstep(blinking,4.52,4.60)*(1-smoothstep(blinking,4.64,4.78));
    dog.eyes.forEach(eye=>{eye.scale.y=lids*(1-yawn*.48);});
    dog.ears.forEach((ear,i)=>{
      const twitch=Math.sin(dog.elapsed*6+i*1.8)*(.023+.08*run)+yawn*.14;
      ear.rotation.x=twitch;ear.rotation.z=(i?-1:1)*(.034+flat*.064);
    });
    dog.tail.rotation.set(flat*-.26+.092*Math.sin(step),Math.sin(dog.elapsed*(7+run*2))*.23,Math.sin(dog.elapsed*9)*(.12+loco*.16+((a==="chase"||a==="nudge")?.22:0)));
    dog.scarf.rotation.x=-loco*.63+.14*state.gust*Math.sin(dog.elapsed*8);
    dog.scarf.rotation.z=(.065+state.gust*.20)*Math.sin(dog.elapsed*4.4);
    const wind=state.windDirection.x*Math.cos(dog.yaw)-state.windDirection.y*Math.sin(dog.yaw);
    for(const {mesh,breeze,stride,offset} of dog.fur){
      mesh.morphTargetInfluences[breeze]=(.16+state.gust*.72+run*.22)*Math.sin(dog.elapsed*4.2+offset)*wind;
      mesh.morphTargetInfluences[stride]=loco*(.40+.55*run)*Math.sin(step+offset);
    }
    for(const [i,leg] of dog.legs.entries()){
      const phase=(dog.phase+(i===0||i===3?0:.5)+(leg.rear?.12:0))%1,stance=lerp(.68,.50,run);
      const excursion=Math.min(.125,pace*stance/f*.5),swing=phase>=stance;
      const sw=swing?(phase-stance)/(1-stance):0;
      const dz=(swing?lerp(-excursion,excursion,smoothstep(sw,0,1)):lerp(excursion,-excursion,phase/stance))*loco;
      const lift=swing?Math.sin(sw*Math.PI)*(.029+.038*run)*loco:0;
      const hipZ=leg.hip.position.z;
      const px=p.x+Math.sin(dog.yaw)*(hipZ+dz)+Math.cos(dog.yaw)*leg.x;
      const pz=p.z+Math.cos(dog.yaw)*(hipZ+dz)-Math.sin(dog.yaw)*leg.x;
      const terrain=clamp(groundY(px,pz)-ground,-.039,.039);
      const reach=leg.rear?-.052:.094;
      poseLeg(leg,leg.hip.position.y+dog.body.position.y-.017-lift-terrain,lerp(dz,reach,flat)+nose*(leg.rear?-.018:.013),flat,dog.body.rotation.x);
    }
    const landing=Math.floor(dog.phase*2);
    if(dt>0&&pace>2.0&&dog.lastPuff!==landing){
      dog.lastPuff=landing;puff(p.x,ground+.035,p.z);
    }
  }
  function update(state,dt,groundY,puff,play){
    const dog=state.dog;
    if(!dog||dt<=0)return;
    const step=Math.min(dt,.055);
    advance(dog,step,play);
    pose(dog,state,step,groundY,puff);
    if(play&&G.practice&&G.canShoot&&!G.charging&&dog.action==="cross")blocksPractice();
  }
  global.AIBAChristmasWestie=Object.freeze({load,update,reset,blocksPractice,isLoose,bushes});
})(window);
