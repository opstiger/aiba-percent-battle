/* ---------------- 篮筐组动力学（PH-3 接触质感 + M1 篮筐组建模） ----------------
   计划见 docs/PHYSICS_PLAN-20260924.md。

   旧篮网是一次统一的形变脉冲，和球从哪儿进、撞多重无关；篮筐和篮板是焊死的静态块。
   这里把近端篮筐组做成"会动的器材"：
     - 篮筐：圆环 + 连接件 + 12 个挂网钩，以篮板上的铰链为轴。被砸时前沿下压、快速颤回
       （真实比赛用的是可回弹的 breakaway 篮筐）。幅度按碰撞冲量。
     - 篮板：以支撑臂为轴轻微晃动，篮筐跟着一起动。
     - 篮网：Verlet 绳网。菱形网结与原 AIBAModelDetail.net() 完全一致（12 列 × 6 行），
       顶端挂在篮筐挂钩上跟着篮筐颤；任何经过的球（物理球、旧系统的球、回放幽灵球）
       都会把网真实推开、拖拽，再弹回原形。
   碰撞几何（ball-physics.js）是静态的；这里的晃动是厘米级的视觉反馈，不回写物理。

   对外：
     AIBAHoopDynamics.buildNear(grp,{rimMat,boardParts})  由 hoop.js 调用
     AIBAHoopDynamics.impact(type,{x,y,z,impulse})        type: rim / board / connector
     AIBAHoopDynamics.kick(amount,dir)                     兼容旧 pulseNet（过场等）
     AIBAHoopDynamics.update(dt)                           由 hoop.js 的 updateNetPulse 每帧调用 */
(function(global){
  "use strict";
  const clamp=(v,a,b)=>v<a?a:(v>b?b:v);
  const RIM={R:.30,tube:.0135};                 // 纤细主圈管径（1.35cm），配合后半弧偏心加强领圈复刻 NBA Arena 180 篮筐
  const BOARD_FACE_Z=-8.56,BOARD_ARM_Y=3.45,BOARD_BACK_Z=-8.68;
  const rimRigs=[];
  const fittingMaterials=new Map();

  /* 阻尼弹簧：a 角度（弧度），v 角速度。f 频率 Hz，zeta 阻尼比。 */
  function spring(f,zeta){return {a:0,v:0,w:2*Math.PI*f,z:zeta};}
  function tuneSpring(s,f,zeta){s.w=2*Math.PI*f;s.z=zeta;}
  function stepSpring(s,dt){
    // 半隐式欧拉，dt 已被切成 ≤ 1/240
    const acc=-s.w*s.w*s.a-2*s.z*s.w*s.v;
    s.v+=acc*dt;s.a+=s.v*dt;
    if(Math.abs(s.a)<1e-5&&Math.abs(s.v)<1e-4){s.a=0;s.v=0;}
  }

  /* 分场地篮架物理配置（HoopPhysicsProfile）：职业场馆紧实 vs 街头松弹 vs 月球低阻尼 */
  const COURT_PROFILES={
    indoor:{rimFreq:10.5,rimZeta:0.16,rollFreq:12.0,rollZeta:0.18,boardFreq:6.2,boardZeta:0.10,netMem:62,netDamp:0.972,netRebound:0.011},
    tokyoRooftop:{rimFreq:9.0,rimZeta:0.14,rollFreq:11.0,rollZeta:0.16,boardFreq:5.5,boardZeta:0.09,netMem:55,netDamp:0.975,netRebound:0.013},
    street:{rimFreq:7.8,rimZeta:0.11,rollFreq:9.6,rollZeta:0.13,boardFreq:4.8,boardZeta:0.08,netMem:50,netDamp:0.978,netRebound:0.014},
    rainyCourt:{rimFreq:8.4,rimZeta:0.15,rollFreq:10.2,rollZeta:0.17,boardFreq:5.2,boardZeta:0.10,netMem:48,netDamp:0.968,netRebound:0.009},
    spanishQuarter:{rimFreq:8.0,rimZeta:0.12,rollFreq:9.8,rollZeta:0.14,boardFreq:5.0,boardZeta:0.085,netMem:52,netDamp:0.976,netRebound:0.013},
    flowerCourt:{rimFreq:8.8,rimZeta:0.13,rollFreq:10.5,rollZeta:0.15,boardFreq:5.4,boardZeta:0.09,netMem:54,netDamp:0.976,netRebound:0.013},
    beachSunset:{rimFreq:8.6,rimZeta:0.13,rollFreq:10.4,rollZeta:0.15,boardFreq:5.3,boardZeta:0.09,netMem:54,netDamp:0.976,netRebound:0.013},
    arcticSnow:{rimFreq:9.8,rimZeta:0.15,rollFreq:11.4,rollZeta:0.17,boardFreq:5.9,boardZeta:0.10,netMem:60,netDamp:0.973,netRebound:0.011},
    medCliff:{rimFreq:8.7,rimZeta:0.13,rollFreq:10.5,rollZeta:0.15,boardFreq:5.4,boardZeta:0.09,netMem:55,netDamp:0.975,netRebound:0.012},
    lunarCrater:{rimFreq:6.2,rimZeta:0.08,rollFreq:7.5,rollZeta:0.09,boardFreq:4.2,boardZeta:0.06,netMem:38,netDamp:0.986,netRebound:0.016}
  };

  const state={
    built:false,hoop:null,
    boardPivot:null,rimPivot:null,
    rimPitch:spring(10.5,.22),rimRoll:spring(12,.23),boardPitch:spring(6.2,.20),
    boardYaw:spring(7,.21),postPitch:spring(3.8,.24),postRoll:spring(4.6,.24),
    arenaMounts:[],
    net:null,lastContactT:-9,clock:0,
    courtPreset:"",profile:COURT_PROFILES.indoor
  };

  const springs=[state.rimPitch,state.rimRoll,state.boardPitch,state.boardYaw,state.postPitch,state.postRoll];
  const rigid=new Set(["indoor","theater90s","lunarCrater"]);
  const chains=new Set(["rainforest","flowerCourt","christmasEve","walkingCastle"]);
  const postRotation=new THREE.Euler(),postOrigin=new THREE.Vector3();
  function mountList(root){return root?(root.userData.hoopMotion??=[]):state.arenaMounts;}
  function bindSupport(root,target,baseZ){
    const holder=new THREE.Group();
    holder.name="hoopSupportFlex";
    holder.position.set(0,0,baseZ);
    target.parent.add(holder);
    target.position.z-=baseZ;
    holder.add(target);
    mountList(root).push({target:holder,position:holder.position.clone(),support:true});
  }
  function bindBoard(root,target,{followRim=false}={}){
    mountList(root).push({target,position:target.position.clone(),followRim});
  }
  function applyMotion(){
    const pitch=clamp(state.postPitch.a,-.010,.010),roll=clamp(state.postRoll.a,-.008,.008);
    const bp=clamp(state.boardPitch.a,-.030,.030),by=clamp(state.boardYaw.a,-.025,.025);
    const rp=clamp(state.rimPitch.a,-.042,.080),rr=clamp(state.rimRoll.a,-.054,.054);
    const place=typeof environmentRoot==="undefined"?null:environmentRoot.userData.hoopMotion;
    const mounts=place||state.arenaMounts;
    const base=mounts.find(m=>m.support)?.position.z??(BOARD_BACK_Z-1.65);
    postOrigin.set(0,0,base);postRotation.set(pitch,0,roll);
    const board=state.boardPivot;
    board.position.copy(state.boardRest).sub(postOrigin).applyEuler(postRotation).add(postOrigin);
    board.rotation.set(pitch+bp,by,roll);
    state.rimPivot.rotation.set(rp,0,rr);
    board.updateMatrixWorld(true);
    for(const m of mounts){
      const {target,position}=m;
      if(m.support){target.rotation.copy(postRotation);continue;}
      if(m.followRim){
        target.position.copy(position).sub(state.rimRest).applyMatrix4(state.rimPivot.matrixWorld);
        target.quaternion.setFromRotationMatrix(state.rimPivot.matrixWorld);
        continue;
      }
      target.position.copy(position).sub(state.boardRest).applyEuler(board.rotation).add(board.position);
      target.rotation.copy(board.rotation);
    }
  }

  function setCourtProfile(preset){
    const key=preset||"indoor";
    if(state.courtPreset===key)return state.profile;
    const p=COURT_PROFILES[key]||(rigid.has(key)?COURT_PROFILES.indoor:COURT_PROFILES.street);
    state.courtPreset=key;state.profile=p;
    tuneSpring(state.rimPitch,p.rimFreq,Math.max(p.rimZeta,key==="indoor"?.25:.17));
    tuneSpring(state.rimRoll,p.rollFreq,p.rollZeta);
    const hardwareDamp=key==="indoor"?.29:rigid.has(key)?.23:.20;
    tuneSpring(state.boardPitch,p.boardFreq,hardwareDamp);
    tuneSpring(state.boardYaw,p.boardFreq*1.18,hardwareDamp);
    tuneSpring(state.postPitch,key==="indoor"?5.6:3.45,hardwareDamp+.04);
    tuneSpring(state.postRoll,key==="indoor"?6.2:4.05,hardwareDamp+.04);
    reset();
    return p;
  }
  function getCourtProfile(){return state.profile;}

  /* ---------- 篮筐（纤细主圈 + 偏心后半弧渐变加强领圈 + L型弹簧底座 + 细挂网环） ---------- */
  function buildRimMeshes(parent,center,dir,mat){
    // parent 的原点就是铰链；center 是篮筐中心相对铰链的偏移
    const s=Math.sign(center.z)||-dir;
    // 1. 顶部纤细主钢圈（前沿纤细轻盈，不再是粗圆环）
    const ring=new THREE.Mesh(new THREE.TorusGeometry(RIM.R,RIM.tube,12,44),mat);
    ring.rotation.x=Math.PI/2;ring.position.copy(center);ring.name="rimRing";
    ring.castShadow=true;ring.receiveShadow=true;parent.add(ring);
    const mount=new THREE.Group();mount.name="arenaRimFittings";parent.add(mount);
    rimRigs.push({parent,center,s,mat,mount,styles:new Map()});
    parent=mount;

    // 2. 圈底连续纤细挂网导轨细环（偏下偏内一点点）
    const tieRail=new THREE.Mesh(new THREE.TorusGeometry(RIM.R-.003,.0042,8,36),mat);
    tieRail.rotation.x=Math.PI/2;
    tieRail.position.set(center.x,center.y-RIM.tube-.005,center.z);
    parent.add(tieRail);

    // 3. 偏心后半弧渐变加强领圈（Eccentric Rear Reinforcement Collar）：
    //    圆心向篮板方向偏置（非同心圆），后半圈与两侧渐粗渐厚、前半圈收细消失，形成真实 NBA 篮筐“一段粗一段细且偏心包覆”的机械轮廓
    const backAngle=s>0?-Math.PI/2:Math.PI/2;
    const arcSegs=22,arcSpan=Math.PI*1.18; // 覆盖后方及左右两侧约 212° 弧段
    const eccOffsetZ=-s*.016;              // 偏心量：整体向篮板方向偏置 1.6cm
    const eccR=RIM.R+.008;
    for(let i=0;i<arcSegs;i++){
      const u=(i+.5)/arcSegs-.5;           // -0.5 .. +0.5（0 为正后方最粗处，两端 ±0.5 渐细收尖）
      const taper=Math.cos(u*Math.PI);     // 0 -> 1 -> 0 平滑渐变
      if(taper<=.05)continue;
      const a=backAngle+u*arcSpan;
      const segLen=(eccR*arcSpan/arcSegs)*1.12;
      const thick=.008+.020*Math.pow(taper,.75); // 径向厚度：从前端 0.8cm 渐粗到后端 2.8cm
      const depth=.010+.036*Math.pow(taper,.85); // 垂向高度：从前端 1.0cm 渐深到后端 4.6cm
      const rMid=eccR+thick*.32;
      const px=center.x+Math.cos(a)*rMid;
      const pz=center.z+eccOffsetZ+Math.sin(a)*rMid;
      const py=center.y-.004-depth*.46;
      const seg=new THREE.Mesh(new THREE.BoxGeometry(thick,depth,segLen),mat);
      seg.position.set(px,py,pz);
      seg.rotation.y=-a;
      parent.add(seg);
    }

    // 4. 连接件：NBA L型下沉式弹簧篮筐底座（与偏心加强领圈后端无缝汇合，绝不伸入篮圈内孔）
    const back=center.z-s*RIM.R,len=Math.abs(back);
    const conn=new THREE.Mesh(new THREE.BoxGeometry(.14,.032,len+.018),mat);
    conn.position.set(center.x,center.y-.008,back/2);conn.name="rimConnector";parent.add(conn);
    const mountPlate=new THREE.Mesh(new THREE.BoxGeometry(.155,.118,.026),mat);
    mountPlate.position.set(center.x,center.y-.046,s*.013);parent.add(mountPlate);
    const botPlate=new THREE.Mesh(new THREE.BoxGeometry(.155,.022,len*.90),mat);
    botPlate.position.set(center.x,center.y-.094,back*.45);parent.add(botPlate);
    for(const sx of [-1,1]){
      const gusset=new THREE.Mesh(new THREE.BoxGeometry(.018,.074,len*.84),mat);
      gusset.position.set(center.x+sx*.065,center.y-.050,back*.44);gusset.rotation.x=-s*.30;parent.add(gusset);
    }

    // 5. 12 个小巧挂网扣环
    const hookGeo=new THREE.BoxGeometry(.012,.018,.012);
    const hooks=[];
    for(let i=0;i<12;i++){
      const a=i/12*Math.PI*2,h=new THREE.Mesh(hookGeo,mat);
      h.position.set(center.x+Math.cos(a)*(RIM.R-.003),center.y-RIM.tube-.010,center.z+Math.sin(a)*(RIM.R-.003));
      parent.add(h);hooks.push(h);
    }
    // The rim and its mounting plates sit under the same canopy or shade as the board.
    for(const part of parent.children)if(part.material===mat)part.receiveShadow=true;
    return {ring,conn,hooks};
  }

  function forgedRimMaterials(venue){
    if(fittingMaterials.has(venue))return fittingMaterials.get(venue);
    const meadow=venue==="flowerCourt",castle=venue==="walkingCastle";
    const map=pixTex(128,128,(ctx,w,h)=>{
      const random=courtWoodRng(meadow?591:castle?1079:2711);
      ctx.fillStyle=meadow?"#504f48":castle?"#57443a":"#788591";ctx.fillRect(0,0,w,h);
      for(let i=0;i<72;i++){
        const x=random()*w,y=random()*h,r=2+random()*19;
        const patch=ctx.createRadialGradient(x,y,0,x,y,r);
        patch.addColorStop(0,i%3?"rgba(19,20,23,.22)":castle?"rgba(158,96,55,.48)":"rgba(197,198,184,.18)");
        patch.addColorStop(1,"rgba(0,0,0,0)");ctx.fillStyle=patch;ctx.fillRect(x-r,y-r,r*2,r*2);
      }
      for(let i=0;i<340;i++){
        ctx.fillStyle=i%4?"#28272545":"#eee4cf39";
        ctx.fillRect(random()*w,random()*h,.4+random()*(meadow||castle?3:12),.35+random()*.9);
      }
    },{smooth:true,mipmaps:true});
    map.wrapS=map.wrapT=THREE.RepeatWrapping;map.repeat.set(4,4);
    const body=new THREE.MeshStandardMaterial({map,roughness:meadow?.87:castle?.84:.57,metalness:meadow?.17:castle?.29:.47});
    const accent=new THREE.MeshStandardMaterial({color:meadow?0x514941:castle?0x7b5540:0x84909f,
      roughness:meadow?.86:castle?.82:.56,metalness:castle?.24:.42});
    const result={body,accent};fittingMaterials.set(venue,result);return result;
  }
  function customRimFittings({center,s,mat},venue){
    const meadow=venue==="flowerCourt",castle=venue==="walkingCastle";
    const group=new THREE.Group();group.name=`venueRimFittings:${venue}`;
    const {body,accent}=forgedRimMaterials(venue);
    const reach=Math.abs(center.z)-RIM.R;
    const plateDepth=meadow?-.061:castle?-.005:.003;
    const mesh=(geometry,material,x,y,z)=>{
      const part=new THREE.Mesh(geometry,material);part.position.set(x,y,z*s);group.add(part);return part;
    };
    const extrude=(outline,depth,bevel)=>{
      const geo=new THREE.ExtrudeGeometry(new THREE.Shape(outline.map(([x,y])=>new THREE.Vector2(x,y))),
        {depth,bevelEnabled:true,bevelSize:bevel,bevelThickness:bevel,bevelSegments:1});
      geo.translate(0,0,-depth/2);return geo;
    };
    const bracket=(outline,width,bevel)=>{
      const geo=extrude(outline,width,bevel);geo.rotateY(-s*Math.PI/2);return geo;
    };
    const plate=meadow?[[-.151,-.083],[-.136,.059],[-.097,.093],[.107,.086],[.148,.052],[.139,-.088],[.091,-.106],[-.103,-.101]]:
      castle?[[-.16,-.112],[-.157,.075],[-.097,.091],[.138,.065],[.168,-.014],[.138,-.118]]:
      [[-.166,-.069],[-.128,-.117],[.128,-.117],[.166,-.069],[.166,.062],[.123,.105],[-.123,.105],[-.166,.062]];
    mesh(extrude(plate,meadow?.030:castle?.049:.056,.007),body,0,-.029,plateDepth);
    const throat=meadow?[[plateDepth,-.066],[plateDepth,.005],[reach*.49,.018],[reach+.008,.008],[reach+.009,-.017],[reach*.56,-.035]]:
      castle?[[plateDepth,-.088],[plateDepth,.011],[reach*.32,.019],[reach+.014,.012],[reach+.015,-.026],[reach*.46,-.054]]:
      [[plateDepth,-.062],[plateDepth,.026],[reach*.48,.027],[reach+.012,.010],[reach+.012,-.025],[reach*.48,-.039]];
    const connector=mesh(bracket(throat,meadow?.092:castle?.126:.117,.006),body,0,0,0);
    connector.name=`${venue}RimNeck`;
    for(const side of [-1,1]){
      const rib=meadow?[[plateDepth+.014,-.091],[plateDepth+.012,-.020],[reach*.84,-.019],[reach*.54,-.038]]:
        castle?[[plateDepth-.003,-.111],[plateDepth+.010,-.023],[reach*.90,-.018],[reach*.66,-.055],[reach*.23,-.104]]:
        [[plateDepth+.018,-.097],[plateDepth+.018,-.008],[reach*.95,-.017],[reach*.47,-.055]];
      mesh(bracket(rib,meadow?.018:castle?.032:.026,.004),body,side*(meadow?.052:.066),0,0);
      for(const y of [-.072,.032]){
        const bolt=mesh(new THREE.CylinderGeometry(.018,.020,.025,6),accent,side*(meadow?.106:.116),y,plateDepth+(meadow?.025:.034));
        bolt.rotation.x=Math.PI/2;
      }
    }
    if(castle){
      // Old weld beads pool where the replacement gussets meet the salvaged plate.
      for(let i=0;i<8;i++){
        const bead=mesh(new THREE.SphereGeometry(.010+(i%3)*.002,6,4),accent,.072,-.096+i*.012,.044+Math.sin(i*1.6)*.004);
        bead.scale.z=.65;
      }
      mesh(extrude([[-.034,-.028],[.038,-.029],[.031,.021],[-.027,.029]],.008,.003),accent,-.085,-.037,.028);
    }
    for(let i=0;i<12;i++){
      const a=i*Math.PI/6+(castle?.038*Math.sin(i*3):0),r=RIM.R-.007;
      const hook=mesh(new THREE.TorusGeometry(meadow?.013:.011,castle?.0048:.0039,5,9,Math.PI*(castle?1.48:1.61)),
        i%4===0?accent:mat,center.x+Math.cos(a)*r,-.022+(castle?.003*Math.cos(i*2):0),
        (center.z+Math.sin(a)*r)*s);
      hook.rotation.y=-a;hook.rotateZ(.18+Math.sin(i*4)*.26);
    }
    // Keep the named neck as an anchor and combine static bolted pieces by material.
    AIBAModelDetail.batch(group,part=>part!==connector);
    connector.castShadow=true;connector.receiveShadow=true;
    return group;
  }
  function setRimStyle(venue){
    const custom=venue==="flowerCourt"||venue==="walkingCastle"||venue==="lunarCrater";
    for(const rig of rimRigs){
      if(custom&&!rig.styles.has(venue)){
        const fittings=customRimFittings(rig,venue);rig.parent.add(fittings);rig.styles.set(venue,fittings);
      }
      rig.mount.visible=!custom;
      for(const [name,mesh] of rig.styles)mesh.visible=name===venue;
    }
  }

  /* ---------- Verlet 绳网 ---------- */
  const NET={cols:12,rows:6,topR:.285,botR:.17,depth:.46,rope:.0065};
  function buildNet(mesh){
    const cols=NET.cols,rows=NET.rows,n=cols*(rows+1);
    const pos=new Float32Array(n*3),prev=new Float32Array(n*3),rest=new Float32Array(n*3);
    const idx=(r,i)=>r*cols+((i%cols)+cols)%cols;
    for(let r=0;r<=rows;r++)for(let i=0;i<cols;i++){
      const t=r/rows,a=(i+(r%2)*.5)/cols*Math.PI*2,rad=NET.topR+(NET.botR-NET.topR)*Math.pow(t,.85);
      const k=idx(r,i)*3;
      // rest：相对篮筐中心的局部坐标（篮筐坐标系）
      rest[k]=Math.cos(a)*rad;rest[k+1]=-NET.depth*t-RIM.tube-.014;rest[k+2]=Math.sin(a)*rad;
    }
    const links=[],rings=[];
    for(let r=0;r<rows;r++)for(let i=0;i<cols;i++){
      // 菱形网结：与 model-detail.js net() 同一拓扑
      for(const j of (r%2===0?[i-1,i]:[i,i+1]))links.push([idx(r,i),idx(r+1,j)]);
    }
    for(let r=1;r<=rows;r++)for(let i=0;i<cols;i++)rings.push([idx(r,i),idx(r,i+1)]);
    const restLen=(pair)=>{const a=pair[0]*3,b=pair[1]*3;return Math.hypot(rest[a]-rest[b],rest[a+1]-rest[b+1],rest[a+2]-rest[b+2]);};
    const linkLen=Float32Array.from(links.map(restLen)),ringLen=Float32Array.from(rings.map(restLen));
    // 渲染：每段绳子两片互相垂直的窄条（任何机位都看得见），8 顶点 / 4 三角
    const segs=links.length,geo=new THREE.BufferGeometry();
    const vtx=new Float32Array(segs*8*3),index=[];
    for(let s=0;s<segs;s++){const o=s*8;index.push(o,o+1,o+2,o+2,o+1,o+3,o+4,o+5,o+6,o+6,o+5,o+7);}
    geo.setAttribute("position",new THREE.BufferAttribute(vtx,3));
    geo.setIndex(index);
    const net={mesh,geo,vtx,pos,prev,rest,restWorld:new Float32Array(n*3),links,rings,linkLen,ringLen,idx,n,acc:0,ready:false};
    return net;
  }

  const tmpV=new THREE.Vector3(),tmpM=new THREE.Matrix4();
  /* 篮筐坐标系 → 世界。rimPivot 的世界矩阵含篮板晃动与篮筐下压。 */
  function rimToWorld(out,x,y,z){
    tmpV.set(x,y,z).add(state.rimCenterLocal).applyMatrix4(state.rimPivot.matrixWorld);
    out[0]=tmpV.x;out[1]=tmpV.y;out[2]=tmpV.z;
  }
  const w3=[0,0,0];
  function resetNet(net){
    state.rimPivot.updateMatrixWorld(true);
    for(let p=0;p<net.n;p++){
      const k=p*3;rimToWorld(w3,net.rest[k],net.rest[k+1],net.rest[k+2]);
      net.pos[k]=net.prev[k]=w3[0];net.pos[k+1]=net.prev[k+1]=w3[1];net.pos[k+2]=net.prev[k+2]=w3[2];
    }
    net.ready=true;
  }

  /* 附近的球：场上所有球 + 回放幽灵球。返回 [x,y,z,vx,vy,vz] 列表（速度按上一帧位置估算）。 */
  const lastBallPos=new WeakMap(),ballBuf=[];
  function gatherBalls(dt){
    ballBuf.length=0;
    const h=state.hoop,consider=mesh=>{
      if(!mesh||!mesh.visible)return;
      const p=mesh.getWorldPosition?mesh.getWorldPosition(tmpV):mesh.position;
      const dx=p.x-h.x,dy=p.y-(h.y-.25),dz=p.z-h.z;
      const last=lastBallPos.get(mesh);
      lastBallPos.set(mesh,[p.x,p.y,p.z]);
      if(dx*dx+dy*dy+dz*dz>1.1)return;
      const inv=dt>0?1/dt:0;
      ballBuf.push([p.x,p.y,p.z,last?(p.x-last[0])*inv:0,last?(p.y-last[1])*inv:0,last?(p.z-last[2])*inv:0]);
    };
    try{if(typeof balls!=="undefined")for(const b of balls)consider(b.mesh);}catch(e){}
    try{if(typeof rep!=="undefined"&&rep&&rep.on&&rep.ghost)consider(rep.ghost);}catch(e){}
    return ballBuf;
  }

  const SUB=1/120,BALL_R=.16;
  /* 休眠：没有球靠近、篮筐篮板也静止时，网已经停在挂好的形状上，整段模拟直接跳过。
     这也让"原状"有精确定义（残余晃动 < .2mm 就吸附到静止形状，复位测试要求 1e-6）。 */
  function springsQuiet(){
    return springs.every(s=>Math.abs(s.a)<.00025&&Math.abs(s.v)<.011);
  }
  function simulateNet(net,dt){
    if(!net.ready)resetNet(net);
    const list=gatherBalls(dt);
    if(net.asleep&&!list.length&&springsQuiet())return;
    net.asleep=false;
    net.acc=Math.min(net.acc+dt,SUB*4);
    const pos=net.pos,prev=net.prev,rest=net.rest,cols=NET.cols;
    const prof=state.profile||COURT_PROFILES.indoor;
    // 检测球穿过网底时触发二段回弹过冲（下坠 -> 向上翻弹振荡）
    const hy=state.hoop?state.hoop.y:3.05;
    let inUpperNet=false;
    for(const b of list){
      if(b[1]<=hy-0.02&&b[1]>=hy-0.36&&b[4]<-0.35){
        inUpperNet=true;net.passActive=true;
        net.passSpeed=Math.max(net.passSpeed||0,Math.hypot(b[3],b[4],b[5]));
      }
    }
    if(net.passActive&&!inUpperNet){
      net.passActive=false;
      const spd=clamp((net.passSpeed||4)/6,0.4,1.35);
      const kickUp=prof.netRebound*spd;
      for(let p=cols;p<net.n;p++){
        const k=p*3,row=(p/cols|0)/NET.rows;
        // 向下拖拽后向上回弹微过冲（受 cap 保护，绝不会翻到篮圈上面）
        net.prev[k+1]-=kickUp*row;
      }
      net.passSpeed=0;
    }
    while(net.acc>=SUB){
      net.acc-=SUB;
      // 顶排钉在挂网钩上（跟着篮筐一起动）
      for(let i=0;i<cols;i++){
        const k=i*3;rimToWorld(w3,rest[k],rest[k+1],rest[k+2]);
        prev[k]=pos[k];prev[k+1]=pos[k+1];prev[k+2]=pos[k+2];
        pos[k]=w3[0];pos[k+1]=w3[1];pos[k+2]=w3[2];
      }
      // 积分 + 形状记忆（尼龙网有挺度，会回到锥形）
      const rw=net.restWorld;
      const dampFactor=prof.netDamp||0.975,mem=(prof.netMem||55)*SUB*SUB;
      for(let p=cols;p<net.n;p++){
        const k=p*3;
        rimToWorld(w3,rest[k],rest[k+1],rest[k+2]);
        rw[k]=w3[0];rw[k+1]=w3[1];rw[k+2]=w3[2];
        const vx=(pos[k]-prev[k])*dampFactor,vy=(pos[k+1]-prev[k+1])*dampFactor,vz=(pos[k+2]-prev[k+2])*dampFactor;
        prev[k]=pos[k];prev[k+1]=pos[k+1];prev[k+2]=pos[k+2];
        pos[k]+=vx+(w3[0]-pos[k])*mem;
        /* 不加常量重力：rest 形状本身就是"挂好的网"，重力已经折进去了。
           这样静止时严格等于 rest，复位（pulseNet(0)）才有明确的"原状"可回；
           下垂与回弹由球的拖拽和形状记忆表现。 */
        pos[k+1]+=vy+(w3[1]-pos[k+1])*mem;
        pos[k+2]+=vz+(w3[2]-pos[k+2])*mem;
      }
      // 球：把网结推到球面外，并带一部分球速（摩擦拖拽）
      for(const b of list){
        const rr=BALL_R+NET.rope*1.6;
        for(let p=cols;p<net.n;p++){
          const k=p*3,dx=pos[k]-b[0],dy=pos[k+1]-b[1],dz=pos[k+2]-b[2],d2=dx*dx+dy*dy+dz*dz;
          if(d2>=rr*rr||d2<1e-10)continue;
          const d=Math.sqrt(d2),push=(rr-d)/d;
          pos[k]+=dx*push;pos[k+1]+=dy*push;pos[k+2]+=dz*push;
          /* 摩擦只往下、往外带：磕筐弹起的球若把网往上拽，网会整张翻到篮筐上面挂着
             （截帧实测出现过）。现实里网几乎只会被球往下拉。 */
          const drag=.55,bvy=Math.min(0,b[4]);
          prev[k]+=(pos[k]-prev[k]-b[3]*SUB)*drag;
          prev[k+1]+=(pos[k+1]-prev[k+1]-bvy*SUB)*drag;
          prev[k+2]+=(pos[k+2]-prev[k+2]-b[5]*SUB)*drag;
          state.lastContactT=state.clock;
        }
      }
      // 绳子：只限最大长度（绳子能松不能拉长）；横向软弹簧保持网口张开
      for(let it=0;it<4;it++){
        for(let l=0;l<net.links.length;l++){
          const a=net.links[l][0]*3,b=net.links[l][1]*3;
          const dx=pos[b]-pos[a],dy=pos[b+1]-pos[a+1],dz=pos[b+2]-pos[a+2],d=Math.sqrt(dx*dx+dy*dy+dz*dz)||1e-9;
          const L=net.linkLen[l];if(d<=L)continue;
          const c=(d-L)/d,pa=net.links[l][0]<cols?0:.5,pb=net.links[l][0]<cols?1:.5;
          pos[a]+=dx*c*pa;pos[a+1]+=dy*c*pa;pos[a+2]+=dz*c*pa;
          pos[b]-=dx*c*pb;pos[b+1]-=dy*c*pb;pos[b+2]-=dz*c*pb;
        }
        for(let l=0;l<net.rings.length;l++){
          const a=net.rings[l][0]*3,b=net.rings[l][1]*3;
          const dx=pos[b]-pos[a],dy=pos[b+1]-pos[a+1],dz=pos[b+2]-pos[a+2],d=Math.sqrt(dx*dx+dy*dy+dz*dz)||1e-9;
          const c=(d-net.ringLen[l])/d*.12;
          pos[a]+=dx*c;pos[a+1]+=dy*c;pos[a+2]+=dz*c;
          pos[b]-=dx*c;pos[b+1]-=dy*c;pos[b+2]-=dz*c;
        }
      }
      // 防翻：网结最多比静止位置高 6cm，再高就把向上的速度吃掉
      for(let p=cols;p<net.n;p++){
        const k=p*3,cap=rw[k+1]+.06;
        if(pos[k+1]>cap){pos[k+1]=cap;if(prev[k+1]<pos[k+1])prev[k+1]=pos[k+1];}
      }
    }
    // 入睡：离静止形状和速度都足够小，就精确吸附回去
    if(!list.length&&springsQuiet()){
      const rw=net.restWorld;let dev=0;
      for(let p=cols;p<net.n;p++){
        const k=p*3;
        dev=Math.max(dev,Math.abs(pos[k]-rw[k]),Math.abs(pos[k+1]-rw[k+1]),Math.abs(pos[k+2]-rw[k+2]),
          Math.abs(pos[k]-prev[k]),Math.abs(pos[k+1]-prev[k+1]),Math.abs(pos[k+2]-prev[k+2]));
      }
      if(dev<2e-4){resetNet(net);net.asleep=true;}
    }
    writeNetGeometry(net);
  }

  function writeNetGeometry(net){
    const pos=net.pos,v=net.vtx,mp=net.mesh.position,w=NET.rope;
    for(let s=0;s<net.links.length;s++){
      const a=net.links[s][0]*3,b=net.links[s][1]*3;
      const ax=pos[a]-mp.x,ay=pos[a+1]-mp.y,az=pos[a+2]-mp.z,bx=pos[b]-mp.x,by=pos[b+1]-mp.y,bz=pos[b+2]-mp.z;
      let dx=bx-ax,dy=by-ay,dz=bz-az;const dl=Math.sqrt(dx*dx+dy*dy+dz*dz)||1;dx/=dl;dy/=dl;dz/=dl;
      // p1 = d × up（水平），p2 = d × p1
      let p1x=-dz,p1y=0,p1z=dx;const l1=Math.sqrt(p1x*p1x+p1z*p1z)||1;p1x/=l1;p1z/=l1;
      const p2x=dy*p1z-dz*p1y,p2y=dz*p1x-dx*p1z,p2z=dx*p1y-dy*p1x;
      const o=s*24;
      const put=(i,x,y,z)=>{v[o+i*3]=x;v[o+i*3+1]=y;v[o+i*3+2]=z;};
      put(0,ax-p1x*w,ay-p1y*w,az-p1z*w);put(1,ax+p1x*w,ay+p1y*w,az+p1z*w);
      put(2,bx-p1x*w,by-p1y*w,bz-p1z*w);put(3,bx+p1x*w,by+p1y*w,bz+p1z*w);
      put(4,ax-p2x*w,ay-p2y*w,az-p2z*w);put(5,ax+p2x*w,ay+p2y*w,az+p2z*w);
      put(6,bx-p2x*w,by-p2y*w,bz-p2z*w);put(7,bx+p2x*w,by+p2y*w,bz+p2z*w);
    }
    net.geo.attributes.position.needsUpdate=true;
    // 自己写的顶点没有法线，受光材质会整片发黑；~1000 顶点，每帧重算很便宜
    net.geo.computeVertexNormals();
  }

  /* ---------- 构建（hoop.js 调用） ---------- */
  function buildNear(grp,opts){
    opts=opts||{};
    const hoop=opts.hoop,dir=-1;                 // 近端篮板在 −z
    state.hoop=hoop;
    // 篮板支点：支撑臂末端（篮板背后上方）
    const boardPivot=new THREE.Group();boardPivot.name="boardPivot";
    boardPivot.position.set(hoop.x,BOARD_ARM_Y,BOARD_BACK_Z);grp.add(boardPivot);
    (opts.boardParts||[]).forEach(o=>{
      if(!o)return;
      o.position.sub(boardPivot.position);boardPivot.add(o);
    });
    // 篮筐铰链：篮板面上、篮筐高度
    const rimPivot=new THREE.Group();rimPivot.name="rimPivot";rimPivot.userData.keepOutdoor=true;
    rimPivot.position.set(hoop.x-boardPivot.position.x,hoop.y-boardPivot.position.y,BOARD_FACE_Z-boardPivot.position.z);
    boardPivot.add(rimPivot);
    boardPivot.userData.keepOutdoor=true;
    state.rimCenterLocal=new THREE.Vector3(0,0,hoop.z-BOARD_FACE_Z);
    buildRimMeshes(rimPivot,state.rimCenterLocal,dir,opts.rimMat);
    state.boardPivot=boardPivot;state.rimPivot=rimPivot;
    state.boardRest=boardPivot.position.clone();state.rimRest=new THREE.Vector3(hoop.x,hoop.y,BOARD_FACE_Z);
    // 篮网网格：位置与旧 netMesh 相同（测试和取景代码读 netMesh.position）
    const mat=new THREE.MeshLambertMaterial({color:0xecece6,side:THREE.DoubleSide});
    const mesh=new THREE.Mesh(new THREE.BufferGeometry(),mat);
    mesh.position.set(hoop.x,hoop.y-.26,hoop.z);mesh.name="clothNet";mesh.frustumCulled=false;
    mesh.userData.keepOutdoor=true;
    const net=buildNet(mesh);mesh.geometry.dispose();mesh.geometry=net.geo;
    grp.add(mesh);
    // 微观物理惊扰粒子池（打铁/砸板震落的木屑浮尘/水珠 + 球员起跳/落地惊起的草屑花粉）
    const foleyMat=new THREE.MeshBasicMaterial({color:0xf8ebd0,transparent:true,opacity:.68,depthWrite:false});
    const foleyMesh=new THREE.InstancedMesh(new THREE.SphereGeometry(1,5,4),foleyMat,56);
    foleyMesh.name="actionMicroFoleyParticles";foleyMesh.count=0;foleyMesh.frustumCulled=false;
    foleyMesh.userData.keepOutdoor=true;
    foleyMesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
    grp.add(foleyMesh);
    state.foley={mesh:foleyMesh,items:[],dummy:new THREE.Object3D(),seed:20261120,wasAir:false};
    state.net=net;state.built=true;
    grp.updateMatrixWorld(true);resetNet(net);writeNetGeometry(net);
    return {mesh,rimPivot,boardPivot};
  }

  function foleyRand(){
    const f=state.foley;
    f.seed=(Math.imul(f.seed,1664525)+1013904223)>>>0;
    return f.seed/4294967296;
  }
  function spawnFoleyBurst(x,y,z,count,speed,sizeBase,upBias,gravity){
    const f=state.foley;if(!f)return;
    for(let i=0;i<count;i++){
      if(f.items.length>=56)f.items.shift();
      const a=foleyRand()*Math.PI*2,sp=(.35+foleyRand()*.95)*speed;
      f.items.push({
        x:x+(foleyRand()-.5)*.14,y:y+(foleyRand()-.5)*.08,z:z+(foleyRand()-.5)*.14,
        vx:Math.cos(a)*sp,vy:upBias+foleyRand()*speed*.65,vz:Math.sin(a)*sp,
        g:gravity,age:0,life:.38+foleyRand()*.42,size:sizeBase*(.65+foleyRand()*.75)
      });
    }
  }

  /* ---------- 冲击 ---------- */
  function impact(type,e){
    if(!state.built||!e)return;
    const J=clamp(Number.isFinite(e.impulse)?e.impulse:2.5,0,12),h=state.hoop;
    if(J<.12||Math.abs((e.z??h.z)-h.z)>3.1)return;
    const x=e.x??h.x,y=e.y??h.y,z=e.z??h.z;
    const stiffness=state.courtPreset==="indoor"?.29:rigid.has(state.courtPreset)?.53:1;
    const side=clamp((x-h.x)/RIM.R,-1,1);
    const chain=chains.has(state.courtPreset);
    if(type==="cosmic"){
      state.rimPitch.v+=5;
      state.rimRoll.v+=1.1;
      state.boardPitch.v+=1.42;
      nudgeNet(.078,side);
      spawnFoleyBurst(h.x,h.y,h.z-.42,14,1.3,.012,.24,3.4);
    }else if(type==="rim"){
      const lever=clamp((z-BOARD_FACE_Z)/(h.z-BOARD_FACE_Z+RIM.R),0,1);
      state.rimPitch.v+=J*stiffness*.56*(.22+.78*lever);
      state.rimRoll.v-=J*stiffness*.37*side;
      state.postPitch.v-=J*stiffness*.025;
      state.postRoll.v-=J*stiffness*.021*side;
      state.boardPitch.v-=J*stiffness*.043;
      nudgeNet(J*(chain?.0065:.0028),side);
      if(J>1.4)spawnFoleyBurst(x,h.y,z,Math.min(16,4+Math.floor(J*1.3)),.45+J*.12,.011,.25,4.2);
    }else if(type==="board"||type==="connector"||type==="support"){
      const rear=z<BOARD_BACK_Z?1:-1;
      const edge=clamp((x-h.x)/.94,-1,1),height=clamp((y-BOARD_ARM_Y)/.57,-1,1);
      state.postPitch.v+=rear*J*stiffness*(type==="support"?.065:.046);
      state.postRoll.v+=edge*J*stiffness*.022;
      if(type!=="support"){
        state.boardPitch.v+=rear*J*stiffness*.20*height;
        state.boardYaw.v-=rear*J*stiffness*.12*edge;
        state.rimPitch.v+=rear*J*stiffness*.12;
        if(chain)nudgeNet(J*.0038,side);
        if(J>1.2)spawnFoleyBurst(x,y,BOARD_FACE_Z+.05,Math.min(18,5+Math.floor(J*1.4)),.55+J*.14,.013,.18,3.6);
      }
    }
    for(const spring of springs)spring.v=clamp(spring.v,-6,6);
  }
  function nudgeNet(amount,side){
    const net=state.net;
    if(!net?.ready)return;
    net.asleep=false;
    for(let p=NET.cols;p<net.n;p++){
      const k=p*3,row=(p/NET.cols|0)/NET.rows;
      net.prev[k+1]+=amount*row;
      net.prev[k]-=amount*row*side*.76;
      net.prev[k+2]-=amount*row*.27;
    }
  }
  /* 兼容旧 pulseNet：过场、回放、旧系统进球仍会调用。刚被真实球碰过就不再额外抖，免得双响。 */
  function kick(amount,dir){
    const net=state.net;if(!net||!net.ready)return false;
    if(state.clock-state.lastContactT<.35)return false;
    const a=clamp(Number(amount)||0,0,1.4),d=clamp(Number(dir)||0,-1,1);
    net.asleep=false;
    for(let p=NET.cols;p<net.n;p++){
      const k=p*3,row=(p/NET.cols|0)/NET.rows;
      const dx=net.pos[k]-state.hoop.x,dz=net.pos[k+2]-state.hoop.z,r=Math.hypot(dx,dz)||1;
      // 往下拽 + 往外鼓 + 按方向偏一点（与旧 deformNet 同一套视觉语言，但由绳网自己弹回）
      net.prev[k+1]+=a*.022*row;
      net.prev[k]-=a*.006*row*dx/r+a*d*.006*row;
      net.prev[k+2]-=a*.006*row*dz/r;
    }
    return true;
  }

  /* 复位：篮筐/篮板弹簧归零，网回到挂好的原状（旧 pulseNet(0) 语义） */
  function reset(){
    if(!state.built)return;
    for(const s of springs){s.a=0;s.v=0;}
    state.lastContactT=-9;
    applyMotion();
    if(state.net){state.net.acc=0;state.net.passActive=false;state.net.passSpeed=0;resetNet(state.net);state.net.asleep=true;writeNetGeometry(state.net);}
  }
  function update(dt){
    if(!state.built)return;
    try{setCourtProfile(document.documentElement.dataset.scenePreset||"indoor");}catch(e){}
    const safe=clamp(Number(dt)||0,0,.05);
    state.clock+=safe;
    // 弹簧按 ≤1/240 切片，帧率不同结果一致
    let left=safe;
    while(left>1e-6){
      const h=Math.min(left,1/240);
      for(const spring of springs)stepSpring(spring,h);
      left-=h;
    }
    applyMotion();
    if(state.net&&state.net.mesh.visible!==false&&safe>0)simulateNet(state.net,safe);
    if(state.foley&&safe>0){
      const f=state.foley;
      try{
        const preset=document.documentElement.dataset.scenePreset||"indoor";
        const isLunar=preset==="lunarCrater";
        if(f.mesh.material?.color)f.mesh.material.color.setHex(isLunar?0xc2cad6:0xf8ebd0);
        if(preset==="flowerCourt"||preset==="rainforest"||isLunar){
          const jump=(typeof P!=="undefined"&&P&&Number(P.jump))||(typeof player!=="undefined"&&player?.g?Math.max(0,player.g.position.y):0);
          const inAir=jump>.035;
          if(inAir!==f.wasAir&&typeof player!=="undefined"&&player?.g?.visible){
            f.wasAir=inAir;
            spawnFoleyBurst(
              player.g.position.x,.06,player.g.position.z,
              isLunar?(inAir?11:15):(inAir?8:11),
              isLunar?(inAir?.68:.92):(inAir?.85:1.15),
              isLunar?.017:.014,
              isLunar?(inAir?.48:.62):(inAir?.65:.85),
              isLunar?.62:3.2
            );
          }
        }
      }catch(e){}
      let count=0;
      const d=f.dummy;
      for(let i=f.items.length-1;i>=0;i--){
        const p=f.items[i];p.age+=safe;
        if(p.age>=p.life){f.items.splice(i,1);continue;}
        p.vy-=p.g*safe;p.x+=p.vx*safe;p.y+=p.vy*safe;p.z+=p.vz*safe;
        const sc=p.size*(1-p.age/p.life*.75);
        d.position.set(p.x,p.y,p.z);d.scale.setScalar(sc);d.updateMatrix();
        f.mesh.setMatrixAt(count++,d.matrix);
      }
      f.mesh.count=count;
      if(count)f.mesh.instanceMatrix.needsUpdate=true;
    }
  }

  /* 远端装饰篮筐：同一套圆环篮筐外观，静态（不接冲击、不跑绳网）。 */
  function buildStaticRim(grp,hoop,boardFaceZ,dir,mat){
    const hinge=new THREE.Group();hinge.name="staticRim";hinge.userData.keepOutdoor=true;
    hinge.position.set(hoop.x,hoop.y,boardFaceZ);grp.add(hinge);
    buildRimMeshes(hinge,new THREE.Vector3(0,0,hoop.z-boardFaceZ),dir,mat);
    return hinge;
  }
  global.AIBAHoopDynamics=Object.freeze({
    buildNear,buildStaticRim,impact,kick,reset,update,
    setCourtProfile,getCourtProfile,setRimStyle,bindBoard,bindSupport,
    get state(){return state;},
    netConfig:NET,
    courtProfiles:COURT_PROFILES
  });
})(window);
