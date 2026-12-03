/* Four places, not four weather skins. All disposable art belongs to environmentRoot.
   Gameplay hoops stay in scene; all randomness here has an independent stream. */
(()=>{
  const enabled=new URLSearchParams(location.search).get("places")!=="classic";
  const palettes={
    outdoorSunny:{ground:"#2b5864",field:"#252938",key:"#d43b73",line:"#f7efdc",shirts:[0xf472b6,0x38bdf8,0xfacc15,0xfb7185,0x2dd4bf,0xffffff,0xa855f7,0x1e293b]},
    walkingCastle:{ground:"#685043",line:"rgba(231,219,191,.80)"},
    rainyCourt:{ground:"#545d60",field:"#35565b",key:"#263f48",line:"#bcb99e",shirts:[0xc9ac65,0x384c52,0x9a6857,0x5e6b64,0xb6b9a4,0x313d50,0x826882,0x687b80]},
    flowerCourt:{ground:"#718b49",field:"#757950",key:"#7c7d50",line:"#eee3bf",shirts:[0xe5c79a,0x3b6472,0xa04f36,0x7a7c47,0xc59356,0xeee2c1,0x514b70,0xc26f58]},
    /* 旧但干净的学校水泥外场:灰蓝 + 海盐绿,低饱和(文档 §4 球场设计)。
       刻意不用荧光街头配色。 */
    /* 浅灰蓝 / 海盐蓝 + 米白线(文档 §球场设计),不做荧光街头配色 */
    medCliff:{ground:"#57585b",field:"#535558",key:"#505255",line:"#dfe1dd",shirts:[0x1c232d,0xf2ece0,0x2c6ba4,0x344150,0xd9cdb4,0x3f7f9e,0xe8e0cf,0x222933]},
    shonanCoast:{ground:"#9a9e97",field:"#6d8686",key:"#5b7676",line:"#eef0e8",shirts:[0xe8e4d8,0x2f4f6b,0x8fa8b4,0xd9d2bd,0x44606d,0xf0ece0,0x7d9aa2,0xc3ccc4]},
    beachSunset:{ground:"#454c59",field:"#294152",key:"#db5478",line:"#faf0dc",shirts:[0xf9a8d4,0x5eead4,0xfdba74,0xfef08a,0x38bdf8,0xf43f5e,0xe2e8f0,0xc084fc]},
    ...AIBAWorldWonders.palettes,
    rainforest:{ground:"#3a4837",field:"#374a38",key:"#324434",line:"#e4dcc0",shirts:[0xb79872,0x4a6152,0x8e7254]}
  };
  const clamp01=x=>Math.max(0,Math.min(1,x));
  function rng(seed){return()=>{seed|=0;seed=seed+0x6D2B79F5|0;let t=Math.imul(seed^seed>>>15,1|seed);t=t+Math.imul(t^t>>>7,61|t)^t;return((t^t>>>14)>>>0)/4294967296;};}
  // Merge transformed primitives into one colored mesh, including normals. No material groups.
  function batch(){
    const pos=[],nor=[],col=[],matrix=new THREE.Matrix4(),normal=new THREE.Matrix3(),v=new THREE.Vector3(),n=new THREE.Vector3(),q=new THREE.Quaternion(),e=new THREE.Euler(),c=new THREE.Color();
    const cube=new THREE.BoxGeometry(1,1,1).toNonIndexed(),sphere=new THREE.SphereGeometry(1,10,7).toNonIndexed(),cone=new THREE.ConeGeometry(1,1,5).toNonIndexed();
    /* "blob":给树冠叶团用的低模球。10×7 的 sphere 约 126 个三角形,
       雨林一棵树几十个叶团、几十棵树,直接把场景从 11.3 万顶到 27.9 万;
       6×4 约 48 个,在叶团这个尺度上圆度已经足够,省掉三分之二。 */
    const blob=new THREE.SphereGeometry(1,6,4).toNonIndexed();
    // Shared eroded, faceted rock profile: continuous rings replace horizontal stacks of boxes.
    const rock=new THREE.CylinderGeometry(.43,.58,1,9,6,false);
    const rp=rock.attributes.position;
    for(let i=0;i<rp.count;i++){
      const x=rp.getX(i),y=rp.getY(i),z=rp.getZ(i),a=Math.atan2(z,x);
      const cut=1+.11*Math.sin(a*3+y*7)+.08*Math.cos(a*5-y*11);
      rp.setXYZ(i,x*cut+.07*Math.sin(y*5),y+.025*Math.sin(a*3)*(1-y*y*4),z*cut+.035*Math.cos(y*9));
    }
    rock.computeVertexNormals();const rockFaces=rock.toNonIndexed();rockFaces.computeVertexNormals();rock.dispose();
    function add(shape,color,x,y,z,w,h,d,rx=0,ry=0,rz=0){
      const geo=shape.isBufferGeometry?shape:shape==="rock"?rockFaces:shape==="sphere"?sphere:shape==="blob"?blob:shape==="cone"?cone:cube,p=geo.attributes.position,a=geo.attributes.normal;
      matrix.compose(v.set(x,y,z),q.setFromEuler(e.set(rx,ry,rz)),n.set(w,h,d));normal.getNormalMatrix(matrix);c.set(color).convertSRGBToLinear();
      for(let i=0;i<p.count;i++){v.fromBufferAttribute(p,i).applyMatrix4(matrix);n.fromBufferAttribute(a,i).applyMatrix3(normal).normalize();pos.push(v.x,v.y,v.z);nor.push(n.x,n.y,n.z);col.push(c.r,c.g,c.b);}
    }
    return {add,box:(color,x,y,z,w,h,d,rx=0,ry=0,rz=0)=>add("box",color,x,y,z,w,h,d,rx,ry,rz),finish(parent,name,basic=false){
      cube.dispose();sphere.dispose();blob.dispose();cone.dispose();rockFaces.dispose();if(!pos.length)return null;
      const geo=new THREE.BufferGeometry();geo.setAttribute("position",new THREE.Float32BufferAttribute(pos,3));geo.setAttribute("normal",new THREE.Float32BufferAttribute(nor,3));geo.setAttribute("color",new THREE.Float32BufferAttribute(col,3));geo.computeBoundingSphere();
      const mesh=new THREE.Mesh(geo,basic?new THREE.MeshBasicMaterial({vertexColors:true}):new THREE.MeshLambertMaterial({vertexColors:true}));mesh.name=name;mesh.receiveShadow=true;parent.add(mesh);return mesh;
    }};
  }
  const hoopSupports=()=>[[-8.62,1],[COURT.farBaseline-.96,-1]];
  function lunarMarkings(bounds,{bootprints,padDust},mobile){
    const cv=document.createElement("canvas");cv.width=mobile?1280:1664;cv.height=mobile?1792:2048;
    const g=cv.getContext("2d"),r=rng(91271);
    const {nearBaseline:near,farBaseline:far}=COURT;
    g.scale(cv.width/bounds.z,cv.height/bounds.w);g.translate(-bounds.x,-bounds.y);
    const line=(x,z,x2,z2)=>{g.beginPath();g.moveTo(x,z);g.lineTo(x2,z2);g.stroke();};
    const arc=(x,z,rad,a=0,b=Math.PI*2)=>{g.beginPath();g.arc(x,z,rad,a,b);g.stroke();};

    // 球员常站的位置只留浅浅的压实磨痕，与基础月尘一起受光。
    for(const {p} of RACKS){
      g.save();
      g.translate(p.x,p.z);
      g.rotate(Math.atan2(p.x,p.z-COURT.nearHoopZ)*.65);
      g.scale(.65,1.04);
      const scuff=g.createRadialGradient(0,0,.04,0,0,1.08);
      scuff.addColorStop(0,"rgba(82,79,77,.19)");
      scuff.addColorStop(.54,"rgba(96,93,92,.10)");
      scuff.addColorStop(1,"rgba(96,93,92,0)");
      g.fillStyle=scuff;g.fillRect(-1.1,-1.1,2.2,2.2);
      g.restore();
    }

    g.strokeStyle=palettes.lunarCrater.line;
    g.globalAlpha=.26;g.lineWidth=.047;
    g.setLineDash([1.24,.12,.78,.09,1.68,.18]);
    g.strokeRect(-COURT.halfWidth,near,COURT.width,COURT.length);
    line(-COURT.halfWidth,COURT.midZ,COURT.halfWidth,COURT.midZ);
    arc(0,COURT.midZ,1.8);
    for(const dir of [1,-1]){
      const base=dir===1?near:far,hz=dir===1?COURT.nearHoopZ:COURT.farHoopZ;
      g.strokeRect(-2.45,dir===1?base:base-5.8,4.9,5.8);
      arc(0,base+dir*5.8,1.8);
      arc(0,hz,1.25,dir===1?0:Math.PI,dir===1?Math.PI:Math.PI*2);
    }

    // 三分弧和两个底角保留更完整的粉线，缺口留给落尘和磨损。
    g.globalAlpha=.43;g.lineWidth=.058;
    g.setLineDash([1.42,.05,.92,.08,1.76,.035]);
    for(const dir of [1,-1]){
      const base=dir===1?near:far,hz=dir===1?COURT.nearHoopZ:COURT.farHoopZ;
      arc(0,hz,6.75,dir===1?.12:Math.PI+.12,dir===1?Math.PI-.12:Math.PI*2-.12);
      for(const side of [-1,1])line(side*6.7,base,side*6.7,hz+dir*.82);
    }

    g.globalCompositeOperation="destination-out";
    for(let i=0;i<180;i++){
      const x=(r()-.5)*16,z=near+r()*(far-near),radius=.12+r()*.42;
      const dust=g.createRadialGradient(x,z,0,x,z,radius);
      dust.addColorStop(0,"rgba(0,0,0,.62)");dust.addColorStop(1,"rgba(0,0,0,0)");
      g.fillStyle=dust;g.globalAlpha=.30+r()*.60;
      g.fillRect(x-radius,z-radius,2*radius,2*radius);
    }
    g.globalCompositeOperation="source-over";g.globalAlpha=1;
    // Accumulated dust surrounds the pad contact points and both hoop anchors.
    const dustPatch=(x,z,width,length,angle,strength)=>{
      g.save();g.translate(x,z);g.rotate(angle);g.scale(width,length);
      const dust=g.createRadialGradient(.08,-.12,.12,0,0,1);
      dust.addColorStop(0,`rgba(127,119,109,${strength})`);
      dust.addColorStop(.56,`rgba(119,113,104,${strength*.67})`);
      dust.addColorStop(1,"rgba(119,113,104,0)");
      g.fillStyle=dust;g.fillRect(-1,-1,2,2);g.restore();
    };
    for(let i=1;i<RACKS.length;i++){
      const a=RACKS[i-1].p,b=RACKS[i].p;
      for(let step=1;step<=6;step++){
        const t=step/7;
        const x=a.x+(b.x-a.x)*t,z=a.z+(b.z-a.z)*t+.40*Math.sin(Math.PI*t);
        dustPatch(x,z,.31,.65,Math.atan2(b.x-a.x,b.z-a.z),.12+.05*(step%2));
      }
    }
    for(const pad of padDust)dustPatch(...pad,.27);
    for(const [z,dir] of hoopSupports()){
      const base=z-dir*1.55;
      dustPatch(.04,base,.70,.66,.25,.26);
      dustPatch(.25,base+.11,.78,.40,-.45,.13);
    }
    // Impressions use a soft disturbed perimeter, a heel/toe outline and worn ribs.
    for(const [x,z,yaw,side,strength] of bootprints){
      dustPatch(x,z,.17,.27,-yaw,strength*.34);
      g.save();g.translate(x,z);g.rotate(-yaw);g.scale(side,1);
      g.globalAlpha=strength;
      g.beginPath();g.moveTo(-.078,-.181);
      g.bezierCurveTo(-.102,-.14,-.067,-.035,-.089,.059);
      g.bezierCurveTo(-.108,.157,-.072,.205,.024,.206);
      g.bezierCurveTo(.112,.197,.113,.132,.092,.059);
      g.bezierCurveTo(.068,.0,.086,-.092,.078,-.156);
      g.bezierCurveTo(.050,-.203,-.047,-.204,-.078,-.181);g.closePath();
      const sole=g.createLinearGradient(-.084,.12,.105,-.04);
      sole.addColorStop(0,"#77736a");sole.addColorStop(.38,"#454440");sole.addColorStop(1,"#56544f");
      g.fillStyle=sole;g.fill();g.clip();
      g.fillStyle="rgba(169,165,153,.87)";
      for(let rib=0;rib<7;rib++){
        const rz=-.157+rib*.050,cut=rib%3===1?.017:.006;
        g.fillRect(-.101,rz,.101-cut,.024);
        g.fillRect(cut,rz-.005,.111-cut,.022);
      }
      g.restore();
    }
    const map=new THREE.CanvasTexture(cv);map.name="lunarCourtMarkings";
    map.anisotropy=Math.min(8,renderer.capabilities.getMaxAnisotropy());
    map.colorSpace=THREE.SRGBColorSpace;
    return map;
  }
  function castleDeckTimber(g,r,z0,length){
    const boards=[];
    const end=z0+length;
    const joint=(x,z,w,slant,bite)=>{
      g.lineTo(x+w*.26,z+slant*.26);
      g.lineTo(x+w*.42,z+slant*.42-bite);
      g.lineTo(x+w*.63,z+slant*.63);
      g.lineTo(x+w,z+slant);
    };
    for(let x=-16;x<16;){
      const w=.31+r()*.38,skew=(r()-.5)*.12;
      let z=z0-r()*5,scarf=0,chip=0;
      while(z<end){
        const next=z+1.5+Math.pow(r(),.72)*5.1;
        const slant=(r()-.5)*.15,bite=r()<.35?.055+r()*.19:0;
        const tone=36+r()*9,stain=r()*5;
        boards.push({x,w,z,next,slant,scarf,bite,chip});
        g.save();
        g.beginPath();g.moveTo(x+.009,z+.009);
        joint(x+.009,z+.009,w-.018,scarf,chip);
        g.lineTo(x+w-.012,next+slant-.011);
        g.lineTo(x+w*.65,next+slant*.65-.011);
        g.lineTo(x+w*.42,next+slant*.42-bite-.011);
        g.lineTo(x+w*.24,next+slant*.24-.011);
        g.lineTo(x+.008,next-.011);g.closePath();
        g.clip();
        const weather=g.createLinearGradient(x,z,x+w*.7,next);
        weather.addColorStop(0,`hsl(${27+stain} 24% ${tone-4}%)`);
        weather.addColorStop(.36,`hsl(${28+stain} 24% ${tone+5}%)`);
        weather.addColorStop(1,`hsl(${26+stain} 27% ${tone-1}%)`);
        g.fillStyle=weather;g.fillRect(x-.02,z-.18,w+.04,next-z+.36);
        g.fillStyle="rgba(42,30,26,.27)";g.fillRect(x,z-.2,.024,next-z+.4);
        g.fillStyle="rgba(223,189,145,.16)";g.fillRect(x+w-.031,z-.2,.013,next-z+.4);
        const split=x+w*(.25+r()*.48),at=z+(next-z)*(.18+r()*.50);
        for(let k=0;k<25;k++){
          const sx=x+r()*w,from=z+r()*(next-z),run=.18+r()*4.4;
          const knot=.026*Math.exp(-Math.abs(sx-split)*11);
          g.strokeStyle=k%4===0?"rgba(45,28,19,.25)":"rgba(220,181,135,.13)";
          g.lineWidth=.004+r()*.014;
          g.beginPath();g.moveTo(sx,from);
          g.bezierCurveTo(sx+knot,from+run*.30,sx+(r()-.5)*.03+knot,from+run*.68,sx+skew*.45,from+run);
          g.stroke();
        }
        if(r()<.49){
          g.strokeStyle="rgba(63,40,25,.45)";g.lineWidth=.020;
          g.beginPath();g.moveTo(split,at);g.lineTo(split+.019,at+.23);
          g.lineTo(split-.013,at+.41);g.lineTo(split-.009,at+.72+r());g.stroke();
          g.lineWidth=.012;g.beginPath();g.ellipse(split,at,w*.105,.13,-.1,0,Math.PI*2);g.stroke();
        }
        for(const endZ of [z+.12,next-.14]){
          for(const off of [.23,.75]){
            const px=x+w*off,pz=endZ+(r()-.5)*.08;
            g.fillStyle="rgba(67,47,32,.24)";g.beginPath();g.ellipse(px,pz,.041,.094,0,0,Math.PI*2);g.fill();
            g.fillStyle="#514337";g.beginPath();g.arc(px,pz,.016,0,Math.PI*2);g.fill();
          }
        }
        g.restore();
        z=next;scarf=slant;chip=bite;
      }
      x+=w;
    }
    for(const [x,z,radius] of [[0,-7.4,2.3],[-7.6,2.8,1.34],[0,-3.8,1.46],[.2,19.5,2.15],[-7.93,15.8,1.22]]){
      const wear=g.createRadialGradient(x,z,0,x,z,radius);
      wear.addColorStop(0,"rgba(48,32,26,.24)");wear.addColorStop(1,"rgba(48,32,26,0)");
      g.fillStyle=wear;g.fillRect(x-radius,z-radius,radius*2,radius*2);
    }
    return boards;
  }
  function surface(name){
    const cv=document.createElement("canvas");cv.width=1536;cv.height=1728;
    const g=cv.getContext("2d"),p=palettes[name],r=rng(91271),D=COURT.floorMaxZ-COURT.floorMinZ;
    g.scale(cv.width/32,cv.height/D);g.translate(16,-COURT.floorMinZ);g.fillStyle=p.ground;g.fillRect(-16,COURT.floorMinZ,32,D);
    const near=COURT.nearBaseline,far=COURT.farBaseline;
    let boards=null;
    if(name==="walkingCastle")boards=castleDeckTimber(g,r,COURT.floorMinZ,D);
    else{
      g.fillStyle=p.field;g.fillRect(-COURT.halfWidth,near,COURT.width,COURT.length);
      g.fillStyle=p.key;g.fillRect(-2.45,near,4.9,5.8);g.fillRect(-2.45,far-5.8,4.9,5.8);
    }
    if(name==="outdoorSunny"){
      // Vice City Art Deco turquoise apron border & geometric terrazzo tiles outside sidelines
      const Z0=COURT.floorMinZ,ZL=COURT.floorMaxZ-COURT.floorMinZ;
      for(let side of [-1,1]){
        g.fillStyle="#224c58";g.fillRect(Math.min(side*7.62,side*16),Z0,Math.abs(16-7.62),ZL);
        g.fillStyle="rgba(39,184,207,.16)";g.fillRect(Math.min(side*7.85,side*8.35),near-1.2,.5,COURT.length+2.4);
      }
      g.strokeStyle="rgba(182,238,245,.26)";g.lineWidth=.03;
      for(let z=near-3;z<far+4;z+=1.4)for(let side of [-1,1]){
        g.beginPath();g.moveTo(side*8.0,z);g.lineTo(side*16,z);g.stroke();
        for(let x=8.2;x<16;x+=1.8){g.beginPath();g.moveTo(side*(x+(Math.floor(z*2)%2)*.45),z);g.lineTo(side*(x+(Math.floor(z*2)%2)*.45),z+1.4);g.stroke();}
      }
      // Subtle pastel court apron fill around baselines
      g.fillStyle="rgba(240,78,140,.22)";g.fillRect(-7.62,near-1.6,15.24,1.6);g.fillRect(-7.62,far,15.24,1.6);
      // Stylized Vice sunset-palm disc inside the center circle (clean background under linework)
      const vg=g.createLinearGradient(0,COURT.midZ-1.7,0,COURT.midZ+1.7);
      vg.addColorStop(0,"#ffb347");vg.addColorStop(.52,"#f04e8c");vg.addColorStop(1,"#27b8cf");
      g.fillStyle=vg;g.beginPath();g.arc(0,COURT.midZ,1.72,0,Math.PI*2);g.fill();
      g.fillStyle="#252938";
      for(let s=0;s<4;s++)g.fillRect(-1.75,COURT.midZ+.28+s*.28,3.5,.07+s*.025);
      // Palm silhouette over center sunset disc
      g.fillStyle="#18202c";
      g.beginPath();g.moveTo(-.12,COURT.midZ+1.5);g.lineTo(.08,COURT.midZ-.1);g.lineTo(.16,COURT.midZ-.1);g.lineTo(.02,COURT.midZ+1.5);g.fill();
      for(let f=0;f<5;f++){
        const a=-Math.PI*.85+f*Math.PI*.42;
        g.beginPath();g.moveTo(.11,COURT.midZ-.1);g.lineTo(.11+Math.cos(a)*.85,COURT.midZ-.1+Math.sin(a)*.55);g.lineTo(.11+Math.cos(a+.22)*.55,COURT.midZ-.1+Math.sin(a+.22)*.35);g.closePath();g.fill();
      }
    }
    if(name==="beachSunset"){
      // Ocean Drive turquoise inner free-throw semicircles & pastel coral/aqua outer apron wave stripes
      const Z0=COURT.floorMinZ,ZL=COURT.floorMaxZ-COURT.floorMinZ;
      for(const side of [-1,1]){
        g.fillStyle="rgba(54,194,206,.18)";g.fillRect(side>0?8.05:-11.2,Z0,.55,ZL);
        g.fillStyle="rgba(219,84,120,.16)";g.fillRect(side>0?8.85:-10.4,Z0,.32,ZL);
      }
      g.fillStyle="rgba(54,194,206,.55)";
      g.beginPath();g.arc(0,near+5.8,1.76,0,Math.PI);g.fill();
      g.beginPath();g.arc(0,far-5.8,1.76,Math.PI,Math.PI*2);g.fill();
      // Coastal sunset horizon ring at center court
      const cg=g.createLinearGradient(0,COURT.midZ-1.7,0,COURT.midZ+1.7);
      cg.addColorStop(0,"#36c2ce");cg.addColorStop(.5,"#db5478");cg.addColorStop(1,"#ffbc6e");
      g.fillStyle=cg;g.beginPath();g.arc(0,COURT.midZ,1.74,0,Math.PI*2);g.fill();
      g.fillStyle=p.field;g.beginPath();g.arc(0,COURT.midZ,1.28,0,Math.PI*2);g.fill();
    }
    if(name==="rainyCourt"){
      /* 场外按用途分带重画(计划 §2.2/§2.5):
           7.62~11.0 湿石板缓冲 → 11.0~11.7 侧沟与路缘 → 11.7~13.3 人行道
           → 13.3~16 町屋墙脚(会被建筑压住,画暗)。真实高差由 rainTown 的路缘盒子做。
         旧版是从 8.2 一路铺到 16 的等宽石板格 —— 正是"统一宽边"的来源。 */
      const Z0=COURT.floorMinZ,ZL=COURT.floorMaxZ-COURT.floorMinZ;
      for(const side of [-1,1]){
        const L=(a,c)=>Math.min(side*a,side*c),W=(a,c)=>Math.abs(c-a);
        g.fillStyle="#59615d";g.fillRect(L(7.62,11),Z0,W(7.62,11),ZL);
        g.strokeStyle="#474f4c";g.lineWidth=.05;
        for(let z=Z0;z<Z0+ZL;z+=1.16){g.beginPath();g.moveTo(side*7.62,z);g.lineTo(side*11,z);g.stroke();}
        for(let x=8.75;x<11;x+=1.12){g.beginPath();g.moveTo(side*x,Z0);g.lineTo(side*x,Z0+ZL);g.stroke();}
        g.fillStyle="#2b3538";g.fillRect(L(11,11.7),Z0,W(11,11.7),ZL);
        g.fillStyle="#5f645d";g.fillRect(L(11.7,13.3),Z0,W(11.7,13.3),ZL);
        g.fillStyle="#3a3e3b";g.fillRect(L(13.3,16),Z0,W(13.3,16),ZL);
      }
      /* 积水集中在场边低处与侧沟一线,不是满场均匀撒点 —— 磨损要有成因(§2.5)。 */
      for(let m=0;m<130;m++){
        const side=m%2?1:-1,t=r();
        g.fillStyle=r()<.5?"rgba(36,52,56,.34)":"rgba(58,74,78,.2)";
        g.beginPath();g.ellipse(side*(7.8+t*t*3.2),Z0+r()*ZL,.32+r()*1.5,.2+r()*.66,r()*3.14,0,6.283);g.fill();
      }
      // 三个入口被踩亮:石板磨出一小片浅色
      for(const [ex,ez] of [[-10.2,-11.6],[10.4,-1.4],[-10.2,6.8]])for(let m=0;m<26;m++){
        g.fillStyle="rgba(168,170,158,.16)";
        g.beginPath();g.ellipse(ex+(r()-.5)*2.6,ez+(r()-.5)*3.4,.3+r()*.6,.22+r()*.4,r()*3.14,0,6.283);g.fill();
      }
    }
    const unpainted=boards?g.getImageData(0,0,cv.width,cv.height):null;
    g.strokeStyle=p.line;g.lineWidth=name==="beachSunset"?.044:.065;
    g.strokeRect(-COURT.halfWidth,near,COURT.width,COURT.length);g.beginPath();g.moveTo(-COURT.halfWidth,COURT.midZ);g.lineTo(COURT.halfWidth,COURT.midZ);g.stroke();
    const circle=(x,z,r,a=0,b=Math.PI*2)=>{g.beginPath();g.arc(x,z,r,a,b);g.stroke();};
    circle(0,COURT.midZ,1.8);
    if(name==="outdoorSunny"){
      // Art Deco pastel cyan & flamingo pink double trim around court perimeter and free-throw arcs
      g.save();
      g.strokeStyle="#27b8cf";g.lineWidth=.09;g.strokeRect(-COURT.halfWidth-.22,near-.22,COURT.width+.44,COURT.length+.44);
      g.strokeStyle="#f04e8c";g.lineWidth=.06;g.strokeRect(-COURT.halfWidth-.42,near-.42,COURT.width+.84,COURT.length+.84);
      g.strokeStyle="#27b8cf";g.lineWidth=.055;circle(0,COURT.midZ,2.02);
      g.restore();
    }
    [1,-1].forEach(dir=>{const base=dir===1?near:far,hz=dir===1?COURT.nearHoopZ:COURT.farHoopZ;
      g.strokeRect(-2.45,dir===1?base:base-5.8,4.9,5.8);circle(0,base+dir*5.8,1.8);circle(0,hz,1.25,dir===1?0:Math.PI,dir===1?Math.PI:Math.PI*2);
      circle(0,hz,6.75,dir===1?.12:Math.PI+.12,dir===1?Math.PI-.12:Math.PI*2-.12);
      [-1,1].forEach(side=>{g.beginPath();g.moveTo(side*6.7,base);g.lineTo(side*6.7,hz+dir*.82);g.stroke();});
    });
    if(unpainted){
      // Reveal the exact underlying grain through flaked paint; preserve the shot markings at playing distance.
      const ink=g.getImageData(0,0,cv.width,cv.height),data=ink.data,base=unpainted.data;
      for(let i=0;i<data.length;i+=4){
        if(data[i]===base[i]&&data[i+1]===base[i+1])continue;
        const x=(i/4)%cv.width,y=Math.floor(i/(4*cv.width));
        const grain=Math.sin(x*.69+Math.sin(y*.057))*.19+Math.sin(x*.031+y*.016)*.20;
        const scuff=Math.sin(x*.093+y*.137+3*Math.sin(y*.019));
        const wear=THREE.MathUtils.clamp(.56+grain+(r()-.5)*.48-(scuff>.88?.48:0),.025,.93);
        for(let k=0;k<3;k++)data[i+k]=base[i+k]+(data[i+k]-base[i+k])*wear;
      }
      g.putImageData(ink,0,0);
    }
    if(name==="spanishQuarter"){
      /* 老街场外分带:被晒旧的石板缓冲 → 路缘 → 门前步道 → 墙脚。
         计划 §B 的验收之一是"门前铺装不会形成宽阔、无用途的空广场"。 */
      const Z0=COURT.floorMinZ,ZL=COURT.floorMaxZ-COURT.floorMinZ;
      for(const side of [-1,1]){
        const L=(a,c)=>Math.min(side*a,side*c),W=(a,c)=>Math.abs(c-a);
        g.fillStyle="#a29175";g.fillRect(L(7.62,10.8),Z0,W(7.62,10.8),ZL);
        g.strokeStyle="#9b8a6f";g.lineWidth=.05;
        for(let z=Z0;z<Z0+ZL;z+=1.55){g.beginPath();g.moveTo(side*7.62,z);g.lineTo(side*10.8,z);g.stroke();}
        for(let x=9.2;x<10.8;x+=1.5){g.beginPath();g.moveTo(side*x,Z0);g.lineTo(side*x,Z0+ZL);g.stroke();}
        g.fillStyle="#9a8a70";g.fillRect(L(10.8,11.3),Z0,W(10.8,11.3),ZL);
        g.fillStyle="#c0b193";g.fillRect(L(11.3,13.3),Z0,W(11.3,13.3),ZL);
        g.fillStyle="#4d4335";g.fillRect(L(13.3,16),Z0,W(13.3,16),ZL);
      }
      // 磨损有成因(§2.5):门口、树池、拱道口被踩亮;墙脚常年积沙偏暖
      for(const [ex,ez] of [[-10.4,8],[10.4,-2.7],[0,-12.4],[-10.6,-4.6]])for(let m=0;m<30;m++){
        g.fillStyle="rgba(216,203,174,.2)";
        g.beginPath();g.ellipse(ex+(r()-.5)*3.2,ez+(r()-.5)*3.8,.34+r()*.8,.26+r()*.5,r()*3.14,0,6.283);g.fill();
      }
      for(let m=0;m<90;m++){
        const side=m%2?1:-1;
        g.fillStyle="rgba(158,138,104,.2)";
        g.beginPath();g.ellipse(side*(12.2+r()*1.4),Z0+r()*ZL,.3+r()*1.1,.2+r()*.5,r()*3.14,0,6.283);g.fill();
      }
    }
    if(name==="arcticSnow"){
      // Sparse swept remnants at the boundary. The central hard court stays bare.
      g.fillStyle="#d1dde1";
      for(let i=0;i<160;i++){
        const side=i%2?1:-1,x=side*(7.55+r()*.9),z=near+r()*COURT.length;
        g.beginPath();g.ellipse(x,z,.04+r()*.24,.1+r()*.48,0,0,Math.PI*2);g.fill();
      }
      g.strokeStyle="rgba(87,107,118,.15)";g.lineWidth=.025;
      for(let i=0;i<80;i++){const x=(r()-.5)*15,z=near+r()*COURT.length;g.beginPath();g.moveTo(x,z);g.lineTo(x+.5,z+.7);g.stroke();}
    }
    if(name==="spanishQuarter"){
      g.strokeStyle="rgba(84,67,48,.25)";g.lineWidth=.025;
      for(let z=near-3;z<far+4;z+=.48)for(let side of [-1,1]){g.beginPath();g.moveTo(side*8.15,z);g.lineTo(side*16,z);g.stroke();}
      for(let i=0;i<75;i++){g.fillStyle=i%2?"rgba(200,150,105,.13)":"rgba(87,49,36,.09)";g.fillRect((r()-.5)*14,near+r()*COURT.length,.3+r()*.7,.06+r()*.16);}
    }
    if(name==="medCliff"){
      /* 洛杉矶天使之门海崖老沥青外场:彻底去掉规则混凝土方格与矩形补丁，
         改为不规则老沥青摊铺色差、锯齿状有机沥青修补块、草边/篮架底座黑色柏油泥渍与重度磨损白线 */
      const Z0=COURT.floorMinZ,ZL=COURT.floorMaxZ-COURT.floorMinZ;
      const drawOrganicBlob=(cx,cz,rx,rz,verts,fill,stroke,lw)=>{
        g.beginPath();
        for(let i=0;i<verts;i++){
          const a=(i/verts)*Math.PI*2;
          const jitter=.68+r()*.64;
          const px=cx+Math.cos(a)*rx*jitter,pz=cz+Math.sin(a)*rz*jitter;
          if(i===0)g.moveTo(px,pz);else g.lineTo(px,pz);
        }
        g.closePath();
        if(fill){g.fillStyle=fill;g.fill();}
        if(stroke){g.strokeStyle=stroke;g.lineWidth=lw||.03;g.stroke();}
      };
      // 1) 不规则大尺度沥青老旧色差(暖灰/冷灰/深浅斑驳，无任何直线网格)
      for(let m=0;m<95;m++){
        const mx=(r()-.5)*30,mz=Z0+r()*ZL,rad=1.4+r()*4.6;
        const rg=g.createRadialGradient(mx,mz,0,mx,mz,rad);
        const c=r()<.45?"150,148,144":(r()<.5?"36,37,40":"68,69,72");
        rg.addColorStop(0,`rgba(${c},${.08+r()*.09})`);rg.addColorStop(1,`rgba(${c},0)`);
        g.fillStyle=rg;g.fillRect(mx-rad,mz-rad,rad*2,rad*2);
      }
      // 2) 不规则柔和老沥青修补块(去掉生硬黑描边，改用低反差柔和渐变色差)
      const patches=[
        [-4.9,-5.4,1.75,1.15],[4.1,-2.1,2.0,1.2],[-2.1,2.6,1.6,1.05],
        [5.8,-7.8,1.9,1.25],[-6.8,-1.5,1.5,1.0],[1.6,-9.4,1.8,.95]
      ];
      for(const [px,pz,rx,rz] of patches){
        drawOrganicBlob(px,pz,rx,rz,13,`rgba(38,40,44,${.13+r()*.08})`,null,0);
        drawOrganicBlob(px+(r()-.5)*.25,pz+(r()-.5)*.2,rx*.75,rz*.7,10,`rgba(44,46,50,.09)`,null,0);
      }
      // 3) 篮架底座四周(新大弧度柱脚 near-2.28) + 底线草坡边缘的黑色柏油/泥土积渍
      drawOrganicBlob(0,near-2.28,1.0,.88,12,"rgba(14,15,17,.58)",null,0);
      drawOrganicBlob(0,near-2.28,1.5,1.2,10,"rgba(22,22,24,.26)",null,0);
      for(let i=0;i<16;i++){
        const ex=(r()-.5)*28,ez=near-2.4+(r()-.5)*.85;
        drawOrganicBlob(ex,ez,.6+r()*1.5,.28+r()*.42,9,`rgba(18,16,14,${.24+r()*.28})`,null,0);
      }
      // 4) 高频投篮区踩踏暗斑(篮下、罚球线、弧顶)
      for(const [wx,wz,wr] of [[0,near+1.7,2.4],[0,near+5.8,2.1],[0,near+7.9,1.9],[-5.4,near+5.2,1.6],[5.4,near+5.2,1.6]]){
        const wg=g.createRadialGradient(wx,wz,0,wx,wz,wr);
        wg.addColorStop(0,"rgba(22,23,26,.24)");wg.addColorStop(.65,"rgba(30,31,34,.09)");wg.addColorStop(1,"rgba(0,0,0,0)");
        g.fillStyle=wg;g.fillRect(wx-wr,wz-wr,wr*2,wr*2);
      }
      // 5) 蜿蜒不规则黑色柏油灌缝裂纹(粗细自然抖动)
      for(let i=0;i<16;i++){
        let cx=(r()-.5)*24,cz=near-1.5+r()*(COURT.length+3);
        const tar=i<7;
        g.strokeStyle=tar?`rgba(14,15,17,${.48+r()*.22})`:`rgba(28,29,32,${.24+r()*.16})`;
        g.lineWidth=tar?(.028+r()*.022):.014;g.lineCap="round";g.beginPath();g.moveTo(cx,cz);
        for(let s=0;s<11;s++){cx+=(r()-.5)*.78;cz+=(r()-.42)*.72;g.lineTo(cx,cz);}
        g.stroke();
      }
      // 6) 禁区两侧罚球站位短刻度线
      g.strokeStyle=p.line;g.lineWidth=.054;
      [1,-1].forEach(dir=>{
        const base=dir===1?near:far;
        for(const d of [1.75,2.65,3.55,4.45])for(const side of [-1,1]){
          g.beginPath();g.moveTo(side*2.45,base+dir*d);g.lineTo(side*2.68,base+dir*d);g.stroke();
        }
      });
    }
    // Grain is painted after stripes: the West Coast lines wear with the pavement.
    for(let i=0;i<18000;i++){
      const x=r()*32-16,z=COURT.floorMinZ+r()*D;g.fillStyle=r()>.5?"rgba(255,240,209,.08)":"rgba(28,32,29,.09)";g.fillRect(x,z,.013+r()*.05,.012+r()*.06);
    }
    if(name==="medCliff"){
      // 重度覆盖在白线之上的粗细沥青颗粒与掉漆侵蚀，让划线显得自然旧化而非刚画的新线
      for(let i=0;i<32000;i++){
        const x=r()*32-16,z=COURT.floorMinZ+r()*D;
        g.fillStyle=r()>.46?"rgba(176,176,172,.095)":"rgba(18,19,22,.145)";
        g.fillRect(x,z,.009+r()*.028,.009+r()*.028);
      }
      // 沿白线/禁区/三分弧大量斑驳掉漆擦痕，露出底色老沥青
      for(let i=0;i<950;i++){
        const x=(r()-.5)*15.6,z=near-.2+r()*13.5;
        g.fillStyle=`rgba(83,85,88,${.42+r()*.36})`;
        g.fillRect(x,z,.03+r()*.14,.02+r()*.09);
      }
    }
    if(name==="beachSunset"){
      for(let i=0;i<95;i++){const x=r()*29-14.5,z=near+r()*COURT.length;g.fillStyle=`rgba(107,109,99,${.08+r()*.2})`;g.fillRect(x,z,.2+r()*1.3,.1+r()*.8);}
      for(let i=0;i<25;i++){let x=r()*28-14,z=near+r()*COURT.length;g.strokeStyle="rgba(51,56,51,.36)";g.lineWidth=.016;g.beginPath();g.moveTo(x,z);for(let j=0;j<6;j++){x+=(r()-.4)*.45;z+=r()*.4;g.lineTo(x,z);}g.stroke();}
      for(let i=0;i<180;i++){g.fillStyle=p.field;g.fillRect((r()-.5)*15.1,near+r()*COURT.length,.1+r()*.25,.025+r()*.065);}
    }
    if(name==="tokyoRooftop"){
      // 天台混凝土伸缩缝 + 边缘黄黑/红白停机坪警示线 + 夜间微湿反光斑块
      const Z0=COURT.floorMinZ,ZL=COURT.floorMaxZ-COURT.floorMinZ;
      g.strokeStyle="rgba(16,20,28,.55)";g.lineWidth=.035;
      for(let z=Z0;z<Z0+ZL;z+=2.4){
        g.beginPath();g.moveTo(-16,z);g.lineTo(-7.62,z);g.stroke();
        g.beginPath();g.moveTo(7.62,z);g.lineTo(16,z);g.stroke();
      }
      // 场边停机坪虚线框
      g.save();g.strokeStyle="rgba(245,180,60,.42)";g.lineWidth=.09;g.setLineDash([.75,.55]);
      g.strokeRect(-11.8,near-2.4,23.6,COURT.length+4.8);
      g.restore();
    }
    AIBAWorldLife.surface(g,name,p,r);
    const tex=new THREE.CanvasTexture(cv);if(boards)tex.castleBoards=boards;tex.name=`placeSurface:${name}`;tex.anisotropy=Math.min(8,renderer.capabilities.getMaxAnisotropy());tex.colorSpace=THREE.SRGBColorSpace;return tex;
  }
  function restore(){
    if(courtFloor?.userData.placeTexture){courtFloor.userData.placeTexture.dispose();delete courtFloor.userData.placeTexture;}
    scene.traverse(o=>{if(o.userData.placeHidden!==undefined){o.visible=o.userData.placeHidden;delete o.userData.placeHidden;}});
    setPlaceHoops(false);
  }
  function buildLunarAerospaceHoops(s,root){
    const lEnv=window.AIBALunarMetal?window.AIBALunarMetal.makeEnvPMREM():null;
    const rr=rng(88412);
    // 1. 拉丝工业钛钢贴图
    const bCv=document.createElement("canvas");bCv.width=512;bCv.height=256;
    const bg=bCv.getContext("2d");
    const bGr=bg.createLinearGradient(0,0,512,256);
    bGr.addColorStop(0,"#c6c9cf");bGr.addColorStop(0.5,"#b2b6bd");bGr.addColorStop(1,"#cfd3da");
    bg.fillStyle=bGr;bg.fillRect(0,0,512,256);
    for(let i=0;i<680;i++){
      const x=rr()*512,y=rr()*256,len=30+rr()*210;
      bg.strokeStyle=rr()>0.44?`rgba(248,250,255,${(0.06+rr()*0.11).toFixed(3)})`:`rgba(36,38,44,${(0.06+rr()*0.11).toFixed(3)})`;
      bg.lineWidth=0.6+rr()*1.3;
      bg.beginPath();bg.moveTo(x,y);bg.lineTo(Math.min(512,x+len),y);bg.stroke();
    }
    const brushedTex=new THREE.CanvasTexture(bCv);
    brushedTex.wrapS=brushedTex.wrapT=THREE.RepeatWrapping;
    brushedTex.colorSpace=THREE.SRGBColorSpace;

    // 2. 硬核工业黄黑斜纹警示涂装贴图 (Industrial Hazard Stripes)
    const hCv=document.createElement("canvas");hCv.width=256;hCv.height=128;
    const hg=hCv.getContext("2d");
    hg.fillStyle="#d29628";hg.fillRect(0,0,256,128);
    hg.fillStyle="#181a1e";
    for(let i=-128;i<384;i+=44){
      hg.beginPath();hg.moveTo(i,128);hg.lineTo(i+22,128);hg.lineTo(i+74,0);hg.lineTo(i+52,0);hg.closePath();hg.fill();
    }
    // 磨损划痕
    for(let i=0;i<160;i++){
      hg.fillStyle=rr()>0.5?"rgba(220,224,230,0.16)":"rgba(15,16,19,0.22)";
      hg.fillRect(rr()*256,rr()*128,4+rr()*18,1.5+rr()*2.5);
    }
    const hazardTex=new THREE.CanvasTexture(hCv);
    hazardTex.wrapS=hazardTex.wrapT=THREE.RepeatWrapping;
    hazardTex.colorSpace=THREE.SRGBColorSpace;

    // 3. Basalt atlas: the left half is the playing face; the right is bare stone.
    const sCv=document.createElement("canvas"),SW=1024,SH=1024;
    sCv.width=SW*2;sCv.height=SH;
    const sg=sCv.getContext("2d");
    sg.save();sg.beginPath();sg.rect(0,0,SW,SH);sg.clip();
    const sGr=sg.createRadialGradient(SW*.46,SH*.42,SW*.05,SW*.5,SH*.5,SW*.56);
    sGr.addColorStop(0,"#84878d");sGr.addColorStop(0.55,"#6b6e74");sGr.addColorStop(0.88,"#52555b");sGr.addColorStop(1,"#3e4046");
    sg.fillStyle=sGr;sg.fillRect(0,0,SW,SH);
    // 粗糙火山玄武岩风化颗粒与斑块
    for(let i=0;i<5500;i++){
      const x=rr()*SW,y=rr()*SH,sz=1.5+rr()*7.5,bright=rr()>0.52;
      sg.fillStyle=bright?`rgba(205,208,214,${(0.05+rr()*0.11).toFixed(3)})`:`rgba(24,26,30,${(0.06+rr()*0.14).toFixed(3)})`;
      sg.fillRect(x,y,sz,sz*(0.6+rr()*0.8));
    }
    // Irregular vesicles cluster on fractures in mare basalt.
    for(let i=0;i<68;i++){
      const cx=rr()*SW,cy=rr()*SH,cr=3+Math.pow(rr(),2.8)*20;
      for(let j=0;j<3;j++){
        const x=cx+(rr()-.5)*cr*3,y=cy+(rr()-.5)*cr*1.8,r=cr*(.3+rr()*.65);
        sg.beginPath();sg.ellipse(x,y+1.4,r,r*.57,-.4+rr()*.9,0,Math.PI*2);
        sg.fillStyle="rgba(158,163,170,.26)";sg.fill();
        sg.beginPath();sg.ellipse(x,y,r*.94,r*.55,-.24,0,Math.PI*2);
        sg.fillStyle="rgba(24,26,30,.45)";sg.fill();
      }
    }
    // 自然岩石裂隙纹路
    for(let i=0;i<18;i++){
      let fx=rr()*SW,fy=rr()*SH,ang=rr()*Math.PI*2;
      sg.strokeStyle="rgba(22,24,28,0.42)";sg.lineWidth=1.4+rr()*2.4;
      sg.beginPath();sg.moveTo(fx,fy);
      for(let k=0;k<7;k++){ang+=(rr()-.5)*.7;fx+=Math.cos(ang)*(18+rr()*32);fy+=Math.sin(ang)*(18+rr()*32);sg.lineTo(fx,fy);}
      sg.stroke();
    }
    sg.restore();sg.drawImage(sCv,0,0,SW,SH,SW,0,SW,SH);
    // 就地手工工业喷漆靶框（略带斑驳、风化、不规整的硬核喷涂质感）
    const paintWeatheredRect=(x,y,w,h,lw,col)=>{
      sg.save();sg.strokeStyle=col;sg.lineWidth=lw;
      sg.setLineDash([42,5,28,4,54,6]);
      sg.strokeRect(x,y,w,h);
      sg.restore();
      // 喷漆剥落点
      for(let i=0;i<110;i++){
        const side=i%4;
        const px=side<2?(x+rr()*w):(side===2?x:x+w)+(rr()-.5)*lw;
        const py=side>=2?(y+rr()*h):(side===0?y:y+h)+(rr()-.5)*lw;
        sg.fillStyle="rgba(104,107,112,0.58)";
        sg.beginPath();sg.arc(px,py,2+rr()*5.5,0,Math.PI*2);sg.fill();
      }
    };
    // 圆形石板上的投篮靶框 (UV 映射到 x∈[-1.02,1.02], y∈[-0.72,0.72])
    paintWeatheredRect(SW*.355,SH*.47,SW*.29,SH*.31,15,"rgba(238,240,244,0.88)");
    paintWeatheredRect(SW*.342,SH*.454,SW*.316,SH*.342,4,"rgba(224,132,38,0.68)");
    // 硬核工业喷涂编号与十字准星
    sg.fillStyle="rgba(232,235,240,0.72)";sg.font="bold 28px Orbitron, monospace";sg.textAlign="center";
    sg.fillText("SEC-07 // BASALT",SW*.5,SH*.26);
    sg.fillStyle="rgba(226,142,44,0.78)";sg.font="bold 20px Orbitron, monospace";
    sg.fillText("LOCAL REGOLITH SLAB · 0.166G",SW*.5,SH*.31);
    const stoneFaceTex=new THREE.CanvasTexture(sCv);
    stoneFaceTex.colorSpace=THREE.SRGBColorSpace;

    // 4. 材质定义：硬核工业拉丝钛灰、磨砂重装枪钢、警示斜纹钢板、粗糙月球玄武岩石板
    const tiMain=new THREE.MeshPhysicalMaterial({
      color:0x7e838b,map:brushedTex,bumpMap:brushedTex,bumpScale:0.008,
      roughness:0.30,metalness:0.84,clearcoat:0.18,clearcoatRoughness:0.36,
      envMap:lEnv,envMapIntensity:1.05
    });
    const tiSilver=new THREE.MeshPhysicalMaterial({
      color:0xc4c9d2,map:brushedTex,bumpMap:brushedTex,bumpScale:0.005,
      roughness:0.22,metalness:0.90,clearcoat:0.25,clearcoatRoughness:0.26,
      envMap:lEnv,envMapIntensity:1.22
    });
    const gunmetal=new THREE.MeshStandardMaterial({
      color:0x2b2e34,bumpMap:brushedTex,bumpScale:0.006,
      roughness:0.38,metalness:0.78,envMap:lEnv,envMapIntensity:0.92
    });
    const hazardMat=new THREE.MeshStandardMaterial({
      map:hazardTex,roughness:0.44,metalness:0.35,envMap:lEnv,envMapIntensity:0.55
    });
    const copperPipe=new THREE.MeshStandardMaterial({
      color:0xb57c46,roughness:0.30,metalness:0.84,envMap:lEnv,envMapIntensity:0.95
    });
    const stoneMat=new THREE.MeshStandardMaterial({
      color:0xd8dce2,map:stoneFaceTex,bumpMap:stoneFaceTex,bumpScale:0.042,
      emissiveMap:stoneFaceTex,emissive:0x8e939c,emissiveIntensity:0.24,
      roughness:0.94,metalness:0.02,vertexColors:true
    });
    const boulderMat=new THREE.MeshStandardMaterial({
      color:0x666970,roughness:0.94,metalness:0.02,flatShading:true
    });
    const amberLamp=new THREE.MeshBasicMaterial({color:0xff9c2a});
    const cyanLamp=new THREE.MeshBasicMaterial({color:0x6ee4ff});

    const {outline,centerY}=AIBABallPhysics.LUNAR_HOOP,segments=outline.length,tau=Math.PI*2;
    const layers=[.0,.24,.58,1];
    const cut=outline.map(([x,y],i)=>{
      const a=i*tau/segments;
      return layers.map((t,j)=>{
        const erosion=j===0?0:.030+.022*Math.sin(a*14+j*.9)+.012*Math.cos(a*23-j*.9);
        const z=.058-(.177+.037*Math.sin(a*3-.4)+.028*Math.cos(a*8))*t+.012*Math.sin(a*9+j*1.7);
        return [x*(1-erosion),(y-centerY)*(1-erosion),z];
      });
    });
    const pos=[],uv=[],shade=[];
    function vertex(point,face,light=1,edgeU=0,edgeV=0){
      const [x,y,z]=point;
      pos.push(x,y,z);shade.push(light,light,light);
      const u=face==="edge"?edgeU:clamp01(.5+x/2.2672),v=face==="edge"?edgeV:clamp01(.5+y/1.5696);
      const inset=.5/SW;
      uv.push((face==="front"?0:.5)+inset+u*(.5-2*inset),v);
    }
    for(const face of ["front","back"]){
      const front=face==="front",last=front?0:layers.length-1;
      const band=(i,r)=>{
        const [x,y,z]=cut[i][last];
        if(r===1)return cut[i][last];
        return [x*r,y*r,(front?.060:-.125)+(z-(front?.060:-.125))*r**2+.007*Math.sin(i*1.7)*r];
      };
      const tri=(a,b,c)=>{for(const p of front?[a,b,c]:[a,c,b])vertex(p,face);};
      const rings=[.0,.36,.65,.85,1];
      for(let k=1;k<rings.length;k++)for(let i=0;i<segments;i++){
        const n=(i+1)%segments,a=band(i,rings[k-1]),b=band(i,rings[k]),c=band(n,rings[k]),d=band(n,rings[k-1]);
        tri(a,b,c);if(k>1)tri(a,c,d);
      }
    }
    for(let i=0;i<segments;i++)for(let j=0;j<layers.length-1;j++){
      const n=(i+1)%segments,light=[.80,1.03,.73][j]*(.89+.12*Math.sin(i*1.37));
      const a=(k,l,u)=>vertex(cut[k][l],"edge",light,u,.14+layers[l]*.72);
      // Each band follows an uneven fracture. Alternating colors show the cut under side light.
      a(i,j,i/segments);a(i,j+1,i/segments);a(n,j,(i+1)/segments);
      a(n,j,(i+1)/segments);a(i,j+1,i/segments);a(n,j+1,(i+1)/segments);
    }
    const stoneSlabGeo=new THREE.BufferGeometry();
    stoneSlabGeo.setAttribute("position",new THREE.Float32BufferAttribute(pos,3));
    stoneSlabGeo.setAttribute("uv",new THREE.Float32BufferAttribute(uv,2));
    stoneSlabGeo.setAttribute("color",new THREE.Float32BufferAttribute(shade,3));
    stoneSlabGeo.computeVertexNormals();

    const supports=new THREE.Group();supports.name="placeHoop:lunarCrater";
    hoopSupports().forEach(([z,dir])=>{
      let rigGrp=new THREE.Group();
      const up=new THREE.Vector3(0,1,0);
      const addBox=(w,h,d,x,y,z,mat=tiMain,rx=0,ry=0,rz=0)=>{
        const m=new THREE.Mesh(new THREE.BoxGeometry(w,h,d),mat);
        m.position.set(x,y,z);if(rx||ry||rz)m.rotation.set(rx,ry,rz);
        m.castShadow=true;m.receiveShadow=true;rigGrp.add(m);return m;
      };
      const addCyl=(rt,rb,h,seg,x,y,z,mat=tiSilver,rx=0,ry=0,rz=0)=>{
        const m=new THREE.Mesh(new THREE.CylinderGeometry(rt,rb,h,seg),mat);
        m.position.set(x,y,z);if(rx||ry||rz)m.rotation.set(rx,ry,rz);
        m.castShadow=true;m.receiveShadow=true;rigGrp.add(m);return m;
      };
      const addBeam=(ax,ay,az,bx,by,bz,w,d,mat=tiMain)=>{
        const a=new THREE.Vector3(ax,ay,az),b=new THREE.Vector3(bx,by,bz);
        const delta=b.clone().sub(a),len=delta.length();
        const m=new THREE.Mesh(new THREE.BoxGeometry(w,len,d),mat);
        m.position.copy(a).add(b).multiplyScalar(0.5);
        m.quaternion.setFromUnitVectors(up,delta.normalize());
        m.castShadow=true;m.receiveShadow=true;rigGrp.add(m);return m;
      };
      const addRodBeam=(ax,ay,az,bx,by,bz,rad,mat=tiSilver)=>{
        const a=new THREE.Vector3(ax,ay,az),b=new THREE.Vector3(bx,by,bz);
        const delta=b.clone().sub(a),len=delta.length();
        const m=new THREE.Mesh(new THREE.CylinderGeometry(rad,rad,len,10),mat);
        m.position.copy(a).add(b).multiplyScalar(0.5);
        m.quaternion.setFromUnitVectors(up,delta.normalize());
        m.castShadow=true;m.receiveShadow=true;rigGrp.add(m);return m;
      };

      const base=z-dir*1.55;
      // 1. 硬核工业月岩压舱笼底座 + 重型液压千斤顶驻地支腿 (Industrial Rock-Ballast Cage Base)
      addBox(.96,.12,1.08,0,.06,base,gunmetal);               // 重型钢底盘
      addBox(.98,.11,1.10,0,.58,base,hazardMat);              // 顶部黄黑工业警示压顶框
      // 四角粗犷焊接工字钢角柱构成压舱石笼
      for(const sx of [-1,1])for(const sz of [-1,1]){
        addBox(.11,.56,.11,sx*.44,.32,base+sz*.48,tiMain);
        // 向外伸出的重型工业液压千斤顶支脚
        const px=sx*.64,pz=base+sz*.60;
        addCyl(.14,.18,.055,10,px,.028,pz,gunmetal);
        addCyl(.062,.062,.34,10,px,.20,pz,tiSilver);
        addCyl(.09,.09,.16,10,px,.32,pz,hazardMat);
        addBeam(sx*.36,.44,base+sz*.38,px,.28,pz,.09,.09,gunmetal);
      }
      // 压舱笼横挡护栏 + 内部就地取材堆叠的月球玄武岩配重石块
      for(const sy of [.24,.42]){
        addBox(.92,.045,.045,0,sy,base+dir*.49,tiSilver);
        addBox(.92,.045,.045,0,sy,base-dir*.49,tiSilver);
        addBox(.045,.045,.98,-.45,sy,base,tiSilver);
        addBox(.045,.045,.98,.45,sy,base,tiSilver);
      }
      for(const [rx,ry,rz,sc] of [[-.20,.26,-.16,.24],[.18,.28,.12,.27],[-.06,.32,.22,.22],[.22,.25,-.20,.20],[0,.36,-.02,.25]]){
        const rk=new THREE.Mesh(new THREE.DodecahedronGeometry(sc,0),boulderMat);
        rk.position.set(rx,ry,base+rz);rk.rotation.set(rx*5,rz*4,ry*3);
        rk.castShadow=true;rk.receiveShadow=true;rigGrp.add(rk);
      }

      // 2. 硬核工业不对称重型工字钢桁架立柱 + 外露液压管路 + 侧挂配电箱
      for(const sx of [-1,1]){
        const mx=sx*.22;
        addBox(.11,3.02,.18,mx,2.02,base,gunmetal);           // 主承重枪钢工字腹板
        addBox(.14,2.98,.036,mx,2.02,base+dir*.085,tiMain);   // 前翼缘
        addBox(.14,2.98,.036,mx,2.02,base-dir*.085,tiMain);   // 后翼缘
        // 后方粗犷液压俯仰主缸与外露铜色液压油管
        addBeam(mx,.52,base-dir*.48,mx,1.72,base-dir*.20,.092,.092,gunmetal);
        addRodBeam(mx,1.58,base-dir*.23,mx,2.62,base-dir*.05,.034,tiSilver);
        addRodBeam(mx+sx*.09,.55,base-dir*.12,mx+sx*.09,2.85,base-dir*.12,.018,copperPipe);
      }
      // 交叉重型工业 X 桁架与铆接连接板
      const trussYs=[.72,1.24,1.76,2.28,2.80,3.34];
      for(let i=0;i<trussYs.length;i++){
        const ty=trussYs[i];
        addBox(.46,.065,.15,0,ty,base,i===0||i===4?hazardMat:tiMain);
        if(i<trussYs.length-1){
          const ny=trussYs[i+1];
          addBeam(-.19,ty,base,.19,ny,base,.044,.048,tiSilver);
          addBeam(.19,ty,base,-.19,ny,base,.044,.048,gunmetal);
        }
      }
      // 右侧外挂工业高压配电箱 + 顶部琥珀色旋转警示灯 (Asymmetrical Hardcore Industrial Detail)
      addBox(.26,.46,.28,.38,1.38,base-dir*.04,gunmetal);
      addBox(.28,.07,.30,.38,1.62,base-dir*.04,hazardMat);
      addCyl(.045,.055,.11,10,.38,1.71,base-dir*.04,amberLamp);
      // 左侧外挂液压储能罐
      addCyl(.095,.095,.68,12,-.36,1.28,base-dir*.06,tiMain);
      addCyl(.102,.102,.08,12,-.36,1.48,base-dir*.06,hazardMat);
      addCyl(.102,.102,.08,12,-.36,1.08,base-dir*.06,hazardMat);

      // 3. 重型斜伸工业悬臂大梁 + 双筒液压斜撑
      for(const sx of [-1,1]){
        const mx=sx*.22;
        addBeam(mx,3.44,base,mx,3.52,z-dir*.12,.11,.14,tiMain);
        addBeam(mx,3.46,base,mx,3.54,z-dir*.12,.048,.16,tiSilver);
        addBeam(mx,2.42,base+dir*.05,mx,2.98,base+dir*.66,.088,.088,gunmetal);
        addRodBeam(mx,2.92,base+dir*.58,mx,3.38,z-dir*.20,.034,tiSilver);
        addCyl(.052,.052,.06,10,mx,2.98,base+dir*.66,copperPipe,Math.PI/2,0,0);
      }
      addBox(.60,.18,.26,0,3.46,base,gunmetal);
      addBox(.62,.07,.28,0,3.58,base,hazardMat);

      // 顶部双联工业工作泛光灯 + 菲涅尔柔化微尘光锥（无硬边，从斜上方照亮粗糙圆形玄武岩石板与篮筐）
      const floodConeGeo=new THREE.CylinderGeometry(0.06,0.62,1.35,16,1,true);
      const floodConeMat=new THREE.ShaderMaterial({
        transparent:true,depthWrite:false,side:THREE.DoubleSide,blending:THREE.AdditiveBlending,fog:false,
        vertexShader:`varying vec2 vUv;varying vec3 vN,vV;
          void main(){
            vUv=uv;
            vec4 mv=modelViewMatrix*vec4(position,1.0);
            vN=normalize(normalMatrix*normal);vV=normalize(-mv.xyz);
            gl_Position=projectionMatrix*mv;
          }`,
        fragmentShader:`varying vec2 vUv;varying vec3 vN,vV;
          void main(){
            float fr=pow(abs(dot(normalize(vN),normalize(vV))),1.9);
            float vFade=smoothstep(0.0,0.65,vUv.y)*smoothstep(1.0,0.82,vUv.y);
            gl_FragColor=vec4(1.0,0.95,0.84,fr*vFade*0.18);
          }`
      });
      const lampLensMat=new THREE.MeshBasicMaterial({color:0xfff6de,side:THREE.DoubleSide});
      for(const sx of [-0.46,0.46]){
        addRodBeam(sx*0.48,3.56,z-dir*0.18,sx,4.18,z+dir*0.36,0.020,tiSilver);
        addBox(0.22,0.09,0.13,sx,4.20,z+dir*0.38,gunmetal);
        const lens=new THREE.Mesh(new THREE.PlaneGeometry(0.18,0.07),lampLensMat);
        lens.position.set(sx,4.15,z+dir*0.39);
        lens.rotation.x=Math.PI/2-dir*0.32;
        rigGrp.add(lens);
        const cone=new THREE.Mesh(floodConeGeo,floodConeMat);
        cone.position.set(sx*0.82,3.52,z+dir*0.24);
        cone.rotation.x=-dir*0.20;cone.rotation.z=sx*0.22;
        rigGrp.add(cone);
      }
      // 4. 月球就地取材粗糙圆形玄武岩石板篮板 (Rough Circular Lunar Basalt Stone Slab Backboard)
      const structure=AIBAModelDetail.batchFixedHardware(rigGrp);
      rigGrp=new THREE.Group();
      const slab=new THREE.Mesh(stoneSlabGeo,stoneMat);
      slab.name="lunarBasaltBackboard";
      slab.position.set(0,3.50,z);
      if(dir===-1)slab.rotation.y=Math.PI;
      slab.castShadow=true;slab.receiveShadow=true;rigGrp.add(slab);

      const backZ=z-dir*.228;
      addBox(.48,.37,.077,0,3.45,backZ,gunmetal);
      addBox(.31,.22,.052,0,3.05,backZ+dir*.014,tiMain);
      for(const index of [5,21,34,50]){
        const [x0,y0]=outline[index],a=index*tau/segments;
        const x=x0,y=y0-centerY;
        addBeam(0,3.40,backZ-dir*.029,dir*x*.91,y0,backZ,.080,.072,gunmetal);
        const claw=new THREE.Group();claw.name="lunarBasaltClamp";
        claw.position.set(x,y,0);claw.rotation.z=Math.atan2(y,x);slab.add(claw);
        const profile=new THREE.Shape([
          [-.17,-.246],[.048,-.246],[.118,-.18],[.113,.031],[.061,.114],[-.154,.114],
          [-.173,.085],[-.071,.071],[.035,.054],[.047,-.169],[-.17,-.169]
        ].map(p=>new THREE.Vector2(...p)));
        const grip=new THREE.ExtrudeGeometry(profile,{depth:.115,bevelEnabled:true,bevelSize:.009,bevelThickness:.007,bevelSegments:2});
        grip.translate(0,0,-.0575);grip.rotateX(Math.PI/2);
        const clamp=new THREE.Mesh(grip,tiMain);clamp.castShadow=true;clamp.receiveShadow=true;claw.add(clamp);
        for(const side of [-1,1]){
          const shoe=new THREE.Mesh(new THREE.BoxGeometry(.084,.106,.022),gunmetal);
          shoe.position.set(-.095,0,side===1?.067:-.159);claw.add(shoe);
          const bolt=new THREE.Mesh(new THREE.CylinderGeometry(.025,.025,.021,6),tiSilver);
          bolt.rotation.x=Math.PI/2;bolt.position.set(-.112,side*.019,side===1?.124:-.252);claw.add(bolt);
        }
      }
      // 石板顶部工业激光测距仪 + 双信标灯
      addBox(.38,.08,.12,0,4.28,z-dir*.02,gunmetal);
      addBox(.40,.025,.13,0,4.33,z-dir*.02,hazardMat);
      addCyl(.020,.020,.035,8,-.11,4.28,z+dir*.045,cyanLamp,Math.PI/2,0,0);
      addCyl(.020,.020,.035,8,.11,4.28,z+dir*.045,amberLamp,Math.PI/2,0,0);
      const board=AIBAModelDetail.batchFixedHardware(rigGrp);
      supports.add(structure,board);
      if(dir>0){AIBAHoopDynamics.bindSupport(root,structure,base);AIBAHoopDynamics.bindBoard(root,board);}
    });
    root.add(supports);
    setPlaceHoops(true,true);
  }
  function makeWeatheredSteelTex(){
    /* 天使之门实景暖灰米水泥色工字弧形立柱贴图:
       哑光风化米灰涂漆(#a8a094) + 上端焊缝铁锈泪痕 + 纵向雨水污渍 + 底部沥青黑渍 */
    const cv=document.createElement("canvas");cv.width=256;cv.height=512;
    const g=cv.getContext("2d"),rr=rng(80291);
    const bg=g.createLinearGradient(0,0,256,0);
    bg.addColorStop(0,"#8e867c");bg.addColorStop(.32,"#aca499");bg.addColorStop(.68,"#9c9489");bg.addColorStop(1,"#7f786f");
    g.fillStyle=bg;g.fillRect(0,0,256,512);
    // 细腻风化水泥/旧漆颗粒斑驳
    for(let i=0;i<420;i++){
      const x=rr()*256,y=rr()*512,rad=2+rr()*11;
      g.fillStyle=rr()<.5?`rgba(232,226,216,${.04+rr()*.07})`:`rgba(52,48,44,${.05+rr()*.08})`;
      g.beginPath();g.arc(x,y,rad,0,Math.PI*2);g.fill();
    }
    // 纵向雨水冲刷与海风盐蚀流痕
    for(let i=0;i<110;i++){
      const x=rr()*256,y=rr()*512,w=1.5+rr()*6,h=22+rr()*125;
      g.fillStyle=rr()<.5?`rgba(236,230,220,${.05+rr()*.08})`:`rgba(46,42,38,${.06+rr()*.10})`;
      g.fillRect(x,y,w,h);
    }
    // 上半段接缝处铁锈流泪痕(还原实景图里弯弧顶部的锈迹)
    for(let i=0;i<22;i++){
      const x=rr()*256,y=35+rr()*135,h=18+rr()*65;
      const rg=g.createLinearGradient(x,y,x,y+h);
      rg.addColorStop(0,"rgba(122,62,28,.45)");rg.addColorStop(1,"rgba(122,62,28,0)");
      g.fillStyle=rg;g.fillRect(x,y,3+rr()*5,h);
    }
    // 柱脚贴近地面处的黑色沥青泥渍渐变
    const baseGrime=g.createLinearGradient(0,435,0,512);
    baseGrime.addColorStop(0,"rgba(24,22,20,0)");baseGrime.addColorStop(1,"rgba(22,20,18,.68)");
    g.fillStyle=baseGrime;g.fillRect(0,435,256,77);
    const tex=new THREE.CanvasTexture(cv);
    tex.wrapS=THREE.RepeatWrapping;tex.wrapT=THREE.RepeatWrapping;tex.colorSpace=THREE.SRGBColorSpace;
    return tex;
  }
  function buildAngelsGateHoops(s,root){
    /* 洛杉矶天使之门公园标志性暖米灰工字截面弧形篮柱 + 直插地面柏油封边 + 银灰铝框透明脏污亚克力篮板 */
    const steelTex=makeWeatheredSteelTex();
    const poleMat=new THREE.MeshStandardMaterial({map:steelTex,bumpMap:steelTex,bumpScale:.022,color:0xc9c2b8,roughness:.84,metalness:.06});
    const alumFrame=new THREE.MeshStandardMaterial({color:0x8e959c,roughness:.44,metalness:.46});
    const darkSteel=new THREE.MeshStandardMaterial({color:0x252a30,roughness:.58,metalness:.36});
    const tarBaseMat=new THREE.MeshStandardMaterial({color:0x1b1c1e,roughness:.95,metalness:.02});
    // 略带球印污渍与 "PARK PROUD LA" 丝印的透明亚克力篮板
    const bCv=document.createElement("canvas");bCv.width=512;bCv.height=300;
    const bg=bCv.getContext("2d"),brr=rng(31904);
    bg.fillStyle="rgba(226,238,248,0.16)";bg.fillRect(0,0,512,300);
    // 亚克力板上的旧球印、海风灰尘与划痕
    for(let i=0;i<55;i++){
      const x=40+brr()*432,y=30+brr()*240,rad=6+brr()*22;
      bg.fillStyle=brr()<.5?"rgba(90,96,104,0.08)":"rgba(240,244,248,0.07)";
      bg.beginPath();bg.arc(x,y,rad,0,Math.PI*2);bg.fill();
    }
    bg.fillStyle="rgba(22,26,30,0.82)";bg.font="bold 14px sans-serif";bg.fillText("PARK PROUD",26,232);
    bg.font="bold 24px sans-serif";bg.fillText("LA",56,258);
    const boardTex=new THREE.CanvasTexture(bCv);boardTex.colorSpace=THREE.SRGBColorSpace;
    const glassMat=new THREE.MeshStandardMaterial({map:boardTex,roughness:.24,metalness:.06,transparent:true,opacity:.92,depthWrite:false,side:THREE.DoubleSide});
    const markMat=new THREE.MeshStandardMaterial({color:0xf0f3f6,roughness:.42,metalness:.12});
    const redMountMat=new THREE.MeshStandardMaterial({color:0xc8241b,roughness:.36,metalness:.28});
    const hoops=new THREE.Group();hoops.name="angelsGateHoops";
    let grp;

    const addShadowBox=(w,h,d,x,y,z,mat,rx=0,ry=0,rz=0)=>{
      const m=new THREE.Mesh(new THREE.BoxGeometry(w,h,d),mat);
      m.position.set(x,y,z);m.rotation.set(rx,ry,rz);m.castShadow=true;m.receiveShadow=true;grp.add(m);return m;
    };

    // 工字/凹槽翼缘弧柱轮廓点(还原实景图侧面可见的凹槽棱线)
    const profile=[
      [-.95,-1.0],[.95,-1.0],[.95,-.52],[.58,-.42],[.58,.42],[.95,.52],
      [.95,1.0],[-.95,1.0],[-.95,.52],[-.58,.42],[-.58,-.42],[-.95,-.52]
    ];
    hoopSupports().forEach(([z,dir])=>{
      grp=new THREE.Group();hoops.add(grp);
      // 还原天使之门实景 90° 大弯弧:柱脚退至篮板后 2.28m，先直立再大弧度水平托住篮板底端(y=3.04)
      const baseZ=z-dir*2.28;
      const p0=new THREE.Vector3(0,-.04,baseZ);
      const p1=new THREE.Vector3(0,1.88,baseZ+dir*.06);
      const p2=new THREE.Vector3(0,3.04,baseZ+dir*.98);
      const p3=new THREE.Vector3(0,3.04,z-dir*.04);
      const curve=new THREE.CubicBezierCurve3(p0,p1,p2,p3);
      const SEGS=26,PN=profile.length;
      const pts=curve.getPoints(SEGS);
      const pos=[],uv=[],idx=[];
      for(let i=0;i<=SEGS;i++){
        const t=i/SEGS,pt=pts[i];
        const tan=curve.getTangent(t).normalize();
        const right=new THREE.Vector3(1,0,0);
        const normal=new THREE.Vector3().crossVectors(tan,right).normalize();
        const rX=.18*(1-t)+.11*t;
        const rZ=.235*(1-t)+.115*t;
        for(let j=0;j<=PN;j++){
          const [px,pz]=profile[j%PN];
          const vx=pt.x+right.x*px*rX+normal.x*pz*rZ;
          const vy=pt.y+right.y*px*rX+normal.y*pz*rZ;
          const vz=pt.z+right.z*px*rX+normal.z*pz*rZ;
          pos.push(vx,vy,vz);
          uv.push(j/PN,t*2.4);
        }
      }
      for(let i=0;i<SEGS;i++){
        for(let j=0;j<PN;j++){
          const a=i*(PN+1)+j,b1=(i+1)*(PN+1)+j,c=(i+1)*(PN+1)+j+1,d=i*(PN+1)+j+1;
          idx.push(a,b1,d,b1,c,d);
        }
      }
      const geo=new THREE.BufferGeometry();
      geo.setAttribute("position",new THREE.Float32BufferAttribute(pos,3));
      geo.setAttribute("uv",new THREE.Float32BufferAttribute(uv,2));
      geo.setIndex(idx);
      geo.computeVertexNormals();
      const pole=new THREE.Mesh(geo,poleMat);
      pole.castShadow=true;pole.receiveShadow=true;grp.add(pole);

      // 2) 柱脚直插地面的不规则黑色柏油封口小丘
      const tarR=rng(9917);
      for(let k=0;k<5;k++){
        const ang=k*1.25+tarR()*.5;
        const mound=new THREE.Mesh(new THREE.CylinderGeometry(.22+tarR()*.12,.30+tarR()*.14,.04+tarR()*.025,9),tarBaseMat);
        mound.position.set(Math.cos(ang)*.10,.018,baseZ+Math.sin(ang)*.10);
        mound.scale.set(1+tarR()*.45,1,.85+tarR()*.45);
        mound.receiveShadow=true;hoops.add(mound);
      }

      const support=grp;grp=new THREE.Group();hoops.add(grp);
      if(dir>0)AIBAHoopDynamics.bindSupport(root,support,baseZ);
      // 3) 篮板后方两根竖向黑钢加强筋 + 实景同款亮红篮筐底座外壳
      addShadowBox(.88,.09,.10,0,3.04,z-dir*.08,darkSteel);
      for(const sx of [-.36,.36]){
        addShadowBox(.048,1.02,.048,sx,3.50,z-dir*.05,darkSteel);
      }
      addShadowBox(.26,.18,.16,0,3.04,z+dir*.05,redMountMat);

      // 4) 透明带旧印亚克力篮板
      const glass=new THREE.Mesh(new THREE.PlaneGeometry(1.86,1.06),glassMat);
      glass.position.set(0,3.50,z+dir*.02);
      glass.castShadow=false;glass.receiveShadow=false;grp.add(glass);

      // 5) 银灰铝合金外框 + 灰色瞄准方框 (castShadow=true -> 地面投出完整镂空方框影子)
      addShadowBox(1.94,.058,.065,0,4.03,z+dir*.02,alumFrame);
      addShadowBox(1.94,.065,.065,0,2.97,z+dir*.02,alumFrame);
      addShadowBox(.058,1.12,.065,-.94,3.50,z+dir*.02,alumFrame);
      addShadowBox(.058,1.12,.065,.94,3.50,z+dir*.02,alumFrame);
      addShadowBox(.62,.040,.022,0,3.44,z+dir*.032,markMat);
      addShadowBox(.62,.040,.022,0,3.07,z+dir*.032,markMat);
      addShadowBox(.040,.40,.022,-.29,3.255,z+dir*.032,markMat);
      addShadowBox(.040,.40,.022,.29,3.255,z+dir*.032,markMat);
      if(dir>0)AIBAHoopDynamics.bindBoard(root,grp);
    });
    root.add(hoops);
    s.medHoops=hoops;
    setPlaceHoops(true,true);
  }
  function themeHoops(s){
    const beach=s.name==="beachSunset",vice=s.name==="outdoorSunny",lunar=s.name==="lunarCrater",tokyo=s.name==="tokyoRooftop",rain=s.name==="rainyCourt",color=beach?0x36c2ce:vice?0xe8edf2:lunar?0xeef1f5:tokyo?0x1f2530:s.name==="arcticSnow"?0x25343e:s.name==="spanishQuarter"?0x635344:rain?0x293a3d:0x526264;
    hoopSupports().forEach(([z,dir])=>{
      const base=z-dir*1.55,b=batch(),faceMarks=batch();
      const finish=()=>{
        const support=new THREE.Group(),board=new THREE.Group();
        s.root.add(support,board);
        b.finish(support,"themedHoopPost");
        faceMarks.finish(board,"themedBackboard");
        if(dir>0){AIBAHoopDynamics.bindSupport(s.root,support,base);AIBAHoopDynamics.bindBoard(s.root,board);}
      };
      if(beach){
        // Vice Beach 大弧度鹅颈篮架 + 热带粉青霓虹包边
        const N=12;
        for(let i=0;i<N;i++){
          const t0=i/N,t1=(i+1)/N,tm=(t0+t1)*.5;
          const a0=t0*Math.PI/2,a1=t1*Math.PI/2,am=tm*Math.PI/2;
          const z0=base+dir*1.55*(1-Math.cos(a0)),y0=3.48*Math.sin(a0);
          const z1=base+dir*1.55*(1-Math.cos(a1)),y1=3.48*Math.sin(a1);
          const len=Math.hypot(z1-z0,y1-y0)+.04;
          const thick=.25-.07*tm;
          const ang=Math.atan2(z1-z0,y1-y0);
          b.box(i%2?0x28bfd4:0xeaf4f6,0,(y0+y1)*.5,(z0+z1)*.5,thick,len,thick,ang,0,0);
        }
        b.box(0x28bfd4,0,.08,base,.56,.16,.56);
        faceMarks.box(0xdaf0f5,0,3.5,z,1.9,1.1,.1);
        const ink=0xe03e7a,cyanInk=0x28bfd4;
        [-1,1].forEach(a=>{faceMarks.box(cyanInk,0,3.5+a*.51,z+dir*.056,1.86,.042,.014);faceMarks.box(cyanInk,a*.915,3.5,z+dir*.056,.042,1.05,.014);
          faceMarks.box(ink,a*.3,3.25,z+dir*.059,.040,.36,.015);faceMarks.box(ink,0,3.25+a*.18,z+dir*.059,.63,.040,.015);});
        faceMarks.box(0xe03e7a,0,3.04,z+dir*.09,.24,.09,.12);
        finish();return;
      }
      b.box(color,0,1.75,base,.24,3.5,.24);b.box(color,0,3.46,z-dir*.76,.22,.22,1.55);
      b.box(lunar?0xcfd5de:vice?0xe03e7a:color,0,2.955,base+dir*.505,.13,1.48,.13,dir*Math.PI/4);b.box(lunar?0xa9a8a6:vice?0x28bfd4:0x757b76,0,.1,base,.75,.2,.75);
      faceMarks.box(lunar?0xdce2ea:vice?0xf4f0ea:tokyo?0x283242:rain?0xc5c1a9:s.name==="spanishQuarter"?0x91988c:0xd6d1b9,0,3.5,z,1.9,1.1,.12);
      const ink=lunar?0xc68059:vice?0x28bfd4:tokyo?0xff4d32:rain?0x704f40:0x384f56;
      const aimInk=lunar?0xf5d18d:vice?0xe03e7a:ink,aimWidth=(lunar||vice)?.044:.035;
      if(vice){
        b.box(0xe03e7a,0,.65,base,.265,.18,.265);
        b.box(0x28bfd4,0,2.25,base,.265,.18,.265);
      }
      for(const a of [-1,1]){
        faceMarks.box(ink,0,3.5+a*.51,z+dir*.066,1.86,.035,.012);
        faceMarks.box(ink,a*.915,3.5,z+dir*.066,.035,1.05,.012);
        faceMarks.box(aimInk,a*.3,3.25,z+dir*.069,aimWidth,.36,.014);
        faceMarks.box(aimInk,0,3.25+a*.18,z+dir*.069,.63,aimWidth,.014);
      }
      for(let x of [-.84,.84])for(let y of [3.04,3.96])faceMarks.box(lunar?0x22262e:0x494640,x,y,z+dir*.073,.035,.035,.025);
      if(lunar){
        // NASA 土星五号白黑滚转涂装 + 金色 Kapton 隔热环 + 钛合金连接件
        b.box(0x1b1f26,0,.55,base,.255,.32,.255);
        b.box(0x1b1f26,0,2.15,base,.255,.26,.255);
        b.box(0xd6a026,0,.95,base,.26,.16,.26);
        b.box(0xc83228,0,3.46,z-dir*.35,.23,.23,.18);
        b.box(0x8c94a0,0,3.46,base,.27,.27,.27);
        for(const side of [-1,1]){
          // Sloped edge catches the low lunar sun along the aluminum extrusion.
          b.box(0xe4e8e9,side*.95,3.5,z+dir*.05,.055,1.1,.055,0,Math.PI/4,0);
          b.box(0xbac4ca,0,3.5+side*.55,z+dir*.05,1.91,.055,.055,Math.PI/4,0,0);
          b.box(0x889198,side*.16,.34,base,.09,.39,.23,0,0,side*.52);
          for(const bz of [-.28,.28]){
            b.box(0xc0bbb1,side*.28,.21,base+bz,.13,.032,.13);
            b.box(0x666463,side*.28,.249,base+bz,.069,.054,.069,0,.35,0);
          }
        }
      }
      if(s.name==="spanishQuarter"||s.name==="beachSunset"){
        const rr=rng(s.name==="spanishQuarter"?197:239);
        for(let j=0;j<32;j++){
          const x=(rr()-.5)*1.75,y=3.05+rr()*.94;
          if(Math.abs(x)<.35&&y<3.47)continue;
          faceMarks.box(j%3===0?0x6e4f36:s.name==="spanishQuarter"?0xb9794e:0x718e89,x,y,z+dir*.078,.03+rr()*.1,.015+rr()*.055,.008);
        }
        // Tag strokes stay outside the inner target rectangle.
        for(let j=0;j<5;j++)b.box(s.name==="spanishQuarter"?0x99452e:0xbe7864,-.76+j*.11,3.77+Math.sin(j)*.06,z+dir*.084,.045,.21,.009,0,0,.28-j*.13);
      }
      finish();
    });setPlaceHoops(true,true);
  }
  function tree(s,b,x,z,style,scale=1){
    const h=(style==="palm"?6.3:style==="bamboo"?4.4:4)*scale;
    b.box(style==="bamboo"?0x6c7750:0x756049,x,h/2,z,.28*scale,h,.3*scale);
    const pivot=new THREE.Group();pivot.position.set(x,h*.85,z);s.root.add(pivot);const leaf=batch();
    if(style==="palm"){
      for(let j=0;j<7;j++){const a=j*Math.PI*2/7;for(let k=0;k<3;k++)leaf.box(k%2?0x557b55:0x3b694c,Math.cos(a)*(k*.65+.45)*scale,.55-k*k*.13,Math.sin(a)*(k*.65+.45)*scale,.7*scale,.1,1.15*scale,.1+k*.18,a+Math.PI/2);}
      leaf.add("sphere",0x64503d,0,.1,0,.3,.26,.3);
    }else if(style==="bamboo"){
      for(let j=0;j<6;j++)leaf.box(j%2?0x71824c:0x405f43,(j%2?1:-1)*.5,j*.3-.5,0,1.3,.08,.35,0,j*.6,(j%2?1:-1)*.3);
      for(let y=.4;y<h;y+=.6)b.box(0x8b9860,x,y,z,.32,.05,.33);
    }else{
      const red=style==="maple",colors=red?[0x975a43,0xb27948,0x73523d]:[0x486c49,0x658451,0x7d995b];
      for(let j=0;j<7;j++){const a=j*2.39;leaf.add("sphere",colors[j%3],Math.cos(a)*.8*scale,(j%3)*.5,Math.sin(a)*.8*scale,(1+s.r()*.35)*scale,.7*scale,(.8+s.r()*.4)*scale);}
    }
    leaf.finish(pivot,`windFoliage:${style}`);s.plants.push({pivot,phase:s.r()*6.28,amp:style==="palm"?.035:.023});
  }
  function lamp(s,b,x,z,h=5,glowHex=0xffdaa0,armDir=1){
    b.box(0x3d4b4c,x,h/2,z,.11,h,.11);b.box(0x3d4b4c,x+armDir*.45,h,z,1,.09,.14);
    const a=batch();a.box(0xffffff,x+armDir*.8,h-.08,z,.38,.08,.28);const m=a.finish(s.root,"streetLamp",true);
    const c=new THREE.Color(glowHex);m.material.color.copy(c).multiplyScalar(.16);
    s.lights.push({mesh:m,threshold:.38+s.r()*.22,baseColor:glowHex===0xffdaa0?null:c});
  }
  function clouds(s){
    const arctic=s.name==="arcticSnow";
    for(let i=0;i<(arctic?2:(s.mobile?6:10));i++){
      const g=new THREE.Group(),b=batch(),rain=s.name==="rainyCourt";g.position.set(-43+s.r()*86,(s.name==="outdoorSunny"?64:rain?16:22)+s.r()*9,-45+s.r()*75);
      for(let j=0;j<7;j++)b.add("sphere",rain?(j%2?0xa9b7ba:0x919fa4):(j%3?0xf5edda:0xdedfd5),(s.r()-.5)*5,(s.r()-.3)*1.1,(s.r()-.5)*2.3,1.7+s.r()*1.5,rain?.65:1+s.r()*.6,1+s.r());
      const cloud=b.finish(g,"organicCloud");if(arctic){cloud.material.color.setHex(0x556a7a);g.position.set(i?52:-47,28+i*5,-54);}
      s.root.add(g);s.clouds.push({g,speed:.15+s.r()*.15});
    }
  }
  function city(s,b){
    b.box(0x636b70,0,-.13,4,118,.12,118);
    // Neon strip batches by hue (only 4 extra draw calls for the entire Art Deco skyline)
    const neonHexes=[0xff2e88,0x18f0ff,0xffc83b,0xb84dff];
    const neonBatches=neonHexes.map(()=>batch());
    const addNeon=(ci,x,y,z,w,h,d,rx=0,ry=0,rz=0)=>neonBatches[ci%4].box(0xffffff,x,y,z,w,h,d,rx,ry,rz);

    // Roads at x=19..27; palm-lined terrazzo sidewalks at x=±17
    for(let side of [-1,1]){
      b.box(0x2d323a,side*23,-.045,4,9,.06,106);b.box(0xb5aa9c,side*17,.02,4,1.6,.16,106);
      b.box(side<0?0x28bfd4:0xe03e7a,side*16.2,.04,4,.14,.18,106);
      for(let z=-47;z<56;z+=4)b.box(0xe2c75a,side*23,.005,z,.09,.012,1.95);
      // Vice City Art Deco & MiMo waterfront towers + retro boutique blocks
      const facadePalette=[0xf48fb1,0x64d8cb,0xfbc093,0xf5eedc,0xb39ddb,0x456b7d];
      for(let j=0;j<8;j++){
        const z=-40+j*13.5,x=side*(34+s.r()*6),kind=(j+(side>0?2:0))%5;
        const face=x-side*.03,wallCol=facadePalette[(j+((side>0)?3:0))%facadePalette.length];
        if(kind===0){                                            // ① Art Deco 阶梯摩天塔:三段收分 + 霓虹垂直鳍片
          const h=44+s.r()*20,w=8.8+s.r()*2;
          for(let t=0;t<3;t++){const th=h*(.42-t*.09),ty=h*(t*.33),tw=w*(1-t*.16);
            b.box(wallCol,x,ty+th/2,z,tw,th,tw*1.05);
            b.box(0xf5eedc,x,ty+th,.0+z,tw+.24,.35,tw*1.05+.24);
            for(let dx=-tw/2+.8;dx<tw/2;dx+=1.45)b.box(0x2a4f60,x+dx,ty+th/2,face-side*(tw*.52),.78,th-1.4,.06);
          }
          addNeon(j,face-side*(w*.42),h*.52,z,.18,h*.82,.26);
          addNeon(j+1,face-side*(w*.34),h*.99,.0+z,.22,.28,w*.72);
          b.box(0xf5eedc,x,h*.99+1.5,z,3.0,3.0,3.0);b.box(0xd8e0e6,x,h*.99+4.5,z,.24,3.4,.24);
          addNeon(j,x,h*.99+6.4,z,.32,.4,.32);
        }else if(kind===1){                                      // ② Ocean Drive 复古酒店:眉毛窗檐 + 霓虹竖匾
          const h=18+s.r()*9,w=10+s.r()*2.5;
          b.box(wallCol,x,h/2,z,w,h,10);
          b.box(0xffffff,x,h+.25,z,w+.45,.45,10.45);
          for(let y=2.6;y<h-1.2;y+=3.0){
            b.box(0xf5eedc,x-side*5.2,y+1.1,z,.45,.16,10.2);     // 迈阿密标志性混凝土"眉毛"遮阳板
            for(let dz=-3.6;dz<=3.6;dz+=2.2)b.box(0x234252,face-side*5.04,y,z+dz,.08,1.45,1.25);
          }
          // 中轴凸出装饰艺术鳍片 + 霓虹包边
          b.box(0xf5eedc,face-side*5.25,h*.55,z,.45,h*.86,1.1);
          addNeon(j,face-side*5.52,h*.55,z,.14,h*.78,.36);
          addNeon(j+1,face-side*5.15,h+.3,z,.24,.22,10.3);
        }else if(kind===2){                                      // ③ 热带俱乐部 & 霓虹商铺:棕榈条纹招牌带
          const h=12.5+s.r()*4.5,w=13.5+s.r()*3;
          b.box(wallCol,x,h/2,z,w,h,11);
          for(let y=3.2;y<h-1.2;y+=3.2)for(let dz=-4.0;dz<=4.0;dz+=2.5)
            b.box(0x233b4a,face-side*5.54,y,z+dz,.08,1.8,1.65);
          b.box(0x1b2130,face-side*5.65,h*.64,z,.28,1.6,9.4);
          addNeon(j,face-side*5.82,h*.64+0.68,z,.12,.14,9.2);
          addNeon(j+1,face-side*5.82,h*.64-0.68,z,.12,.14,9.2);
          addNeon(j+2,face-side*5.75,h+.28,z,.18,.18,10.6);
        }else if(kind===3){                                      // ④ 海滨海景公寓:流线弧角阳台阵列
          const h=32+s.r()*14,w=7.2+s.r()*1.8;
          b.box(wallCol,x,h/2,z,w,h,9.8);
          for(let y=3;y<h-1.2;y+=2.8){
            b.box(0xf7f2e8,face-side*(w*.5+0.4),y-1.05,z,1.2,.18,9.6);
            b.box(side>0?0x64d8cb:0xf48fb1,face-side*(w*.5+0.95),y-.45,z,.12,.14,9.6);
            for(let dz=-3.4;dz<=3.4;dz+=2.1)b.box(0x2a4e5e,face-side*(w*.5+0.04),y,z+dz,.08,1.55,1.25);
          }
          addNeon(j+1,face-side*(w*.5+0.98),h+.3,z,.16,.24,9.6);
        }else{                                                   // ⑤ MiMo 错层精品楼:斜翼挑檐 + 霓虹冠
          const h=17+s.r()*7,w=11+s.r()*2;
          b.box(wallCol,x,h/2,z,w,h,10);
          for(let y=3;y<h-1.2;y+=3.2)for(let dz=-3.6;dz<=3.6;dz+=2.4)
            b.box(0x294452,face-side*5.04,y,z+dz,.08,1.65,1.25);
          for(let t=0;t<3;t++)b.box(t%2?0xf5eedc:wallCol,x,h+.4+t*.65,z,w*(1-t*.2),.58,10*(1-t*.18));
          addNeon(j,face-side*5.12,h+.25,z,.16,.2,10.2);
        }
      }
      // 佛罗里达皇家棕榈林立 + 粉青霓虹街灯
      for(let z=-16;z<30;z+=12){
        tree(s,b,side*17,z,"palm",.82);
        lamp(s,b,side*17.3,z+5,5,side<0?0x18f0ff:0xff2e88,-side);
      }
    }

    // 场地铁丝网围栏 (cage court) + 粉青装饰顶杆
    const FX=10.5,FZ0=-15.5,FZ1=25.5,FH=3.6;
    for(const sx of [-1,1]){
      for(let z=FZ0;z<=FZ1;z+=2.6)b.box(0x3b4852,sx*FX,FH/2,z,.10,FH,.10);
      b.box(sx<0?0x28bfd4:0xe03e7a,sx*FX,FH,(FZ0+FZ1)/2,.085,.085,FZ1-FZ0);
      for(const y of [FH*.5,.15])b.box(0x4a5862,sx*FX,y,(FZ0+FZ1)/2,.07,.07,FZ1-FZ0);
    }
    for(const [z] of [[FZ0],[FZ1]]){
      for(let x=-FX;x<=FX;x+=2.6)b.box(0x3b4852,x,FH/2,z,.10,FH,.10);
      b.box(0x28bfd4,0,FH,z,FX*2,.085,.085);
      for(const y of [FH*.5,.15])b.box(0x4a5862,0,y,z,FX*2,.07,.07);
    }
    const meshCv=document.createElement("canvas");meshCv.width=meshCv.height=64;
    const mg=meshCv.getContext("2d");mg.strokeStyle="rgba(196,216,228,.85)";mg.lineWidth=3;
    for(let i=-64;i<128;i+=16){mg.beginPath();mg.moveTo(i,0);mg.lineTo(i+64,64);mg.stroke();
      mg.beginPath();mg.moveTo(i,64);mg.lineTo(i+64,0);mg.stroke();}
    const meshTex=new THREE.CanvasTexture(meshCv);
    meshTex.wrapS=meshTex.wrapT=THREE.RepeatWrapping;meshTex.name="cageMesh";
    const cageMat=new THREE.MeshBasicMaterial({map:meshTex,transparent:true,opacity:.48,side:THREE.DoubleSide,depthWrite:false});
    const cage=new THREE.Group();
    const panel=(w,h,x,y,z,ry)=>{
      const t=meshTex.clone();t.needsUpdate=true;t.wrapS=t.wrapT=THREE.RepeatWrapping;t.repeat.set(w/1.6,h/1.6);
      const m=cageMat.clone();m.map=t;
      const mesh=new THREE.Mesh(new THREE.PlaneGeometry(w,h),m);
      mesh.position.set(x,y,z);mesh.rotation.y=ry;cage.add(mesh);
    };
    panel(FZ1-FZ0,FH,-FX,FH/2,(FZ0+FZ1)/2,Math.PI/2);
    panel(FZ1-FZ0,FH, FX,FH/2,(FZ0+FZ1)/2,Math.PI/2);
    panel(FX*2,FH,0,FH/2,FZ0,0);panel(FX*2,FH,0,FH/2,FZ1,0);
    meshTex.dispose();cageMat.dispose();
    cage.name="cityCageFence";s.root.add(cage);s.cage=cage;

    // 篮筐后方横跨街道的 Vice City Art Deco 天际线 + 霓虹楼冠
    const backPal=[0xf48fb1,0x64d8cb,0xfbc093,0x34465e,0xb39ddb,0x456b7d,0xf5eedc];
    for(let i=0;i<7;i++){
      const x=(i===3)?0:(-29+i*10),h=(i===3)?28:(26+s.r()*30),col=backPal[i%backPal.length];
      b.box(col,x,h/2,-48,8.4,h,8);
      b.box(0xf5eedc,x,h+.55,-48,6.4,1.1,6.2);
      b.box(col,x,h+1.5,-48,3.2,1.2,3.4);
      addNeon(i,x,h+2.25,-48,.35,2.2,.35);
      addNeon(i+1,x,h+.1,-43.8,8.4,.22,.22);
      for(let y=3;y<h;y+=2.8){
        b.box(0xf0e9da,x,y-.9,-43.94,8.2,.12,.1);
        for(let dx=-2.7;dx<=2.8;dx+=1.8)b.box((i+Math.round(y))%3?0x274d60:0xe88cb5,x+dx,y,-43.88,1.1,1.65,.06);
      }
      b.box(i%2?0xd43b73:0x27b8cf,x,2.5,-43.3,8.0,.45,1.5);
      addNeon(i%2?0:1,x,2.76,-42.5,7.8,.16,.16);
      for(let dx of [-2.5,0,2.5])b.box(0x1b2434,x+dx,1.2,-43.8,1.8,2,.12);
    }

    // 4 组颜色独立的霓虹批次提交进 s.lights
    neonBatches.forEach((nb,idx)=>{
      const m=nb.finish(s.root,`viceNeonTrim_${idx}`,true);
      if(!m)return;
      const c=new THREE.Color(neonHexes[idx]);
      m.material.color.copy(c).multiplyScalar(.16);
      s.lights.push({mesh:m,threshold:.18+idx*.17,baseColor:c,pulsePhase:idx*1.57});
    });

    // 场边道具 ①：街头 Boombox 音响 + 涂鸦冰桶 (x=-11.6, z=0.4, 高度 <1.1m)
    b.box(0x1f2430,-11.6,.48,0.4,.42,.36,.92);
    b.box(0x28bfd4,-11.58,.30,0.4,.44,.06,.94);
    b.box(0xe03e7a,-11.38,.48,0.16,.04,.24,.24);
    b.box(0xe03e7a,-11.38,.48,0.64,.04,.24,.24);
    b.box(0xd8e0ea,-11.6,.72,0.4,.08,.12,.58);
    b.box(0xff528e,-11.7,.28,1.35,.48,.52,.66);
    b.box(0xffffff,-11.7,.56,1.35,.52,.07,.70);

    // 场边道具 ②：Wynwood 街头涂鸦墙画看板 (x=-15.2, z=-14.2, 顶高 <3.9m 远低于菜单环绕与视线)
    for(const [px,pz] of [[-16.4,-15.4],[-14.0,-13.0]])b.box(0x2d3540,px,1.9,pz,.16,3.8,.16);
    const mwCv=document.createElement("canvas");mwCv.width=512;mwCv.height=256;
    const mwg=mwCv.getContext("2d");
    const mwgGr=mwg.createLinearGradient(0,0,512,256);
    mwgGr.addColorStop(0,"#201538");mwgGr.addColorStop(.5,"#d43b73");mwgGr.addColorStop(1,"#ffae42");
    mwg.fillStyle=mwgGr;mwg.fillRect(0,0,512,256);
    mwg.fillStyle="#18f0ff";for(let k=0;k<4;k++)mwg.fillRect(24,180+k*15,464,6);
    mwg.fillStyle="#161b26";mwg.beginPath();mwg.arc(390,115,58,0,Math.PI*2);mwg.fillStyle="#ffcf56";mwg.fill();
    mwg.fillStyle="#ffffff";mwg.font="900 50px sans-serif";mwg.textAlign="center";mwg.fillText("VICE CITY",240,104);
    mwg.fillStyle="#28f0ff";mwg.font="bold 26px sans-serif";mwg.fillText("LEONIDA 86 // WYNWOOD",240,150);
    const mwTex=new THREE.CanvasTexture(mwCv);mwTex.colorSpace=THREE.SRGBColorSpace;
    const mwMesh=new THREE.Mesh(new THREE.BoxGeometry(3.8,2.1,.14),new THREE.MeshLambertMaterial({map:mwTex}));
    mwMesh.position.set(-15.2,2.55,-14.2);mwMesh.rotation.y=Math.PI*.25;mwMesh.name="wynwoodMuralBoard";s.root.add(mwMesh);

    // 彩蛋 ①：莱奥尼达沼泽鳄鱼 + "GATOR XING" 警示牌 (x=12.8, z=-10.5, 高<0.8m)
    b.box(0xf4c542,13.6,.56,-11.4,.04,.38,.38,0,Math.PI*.1,Math.PI/4);
    b.box(0x3b444a,13.6,.22,-11.4,.05,.46,.05);
    const gatorG=new THREE.Group();gatorG.name="leonidaAlligator";gatorG.position.set(12.8,0,-10.5);gatorG.rotation.y=-Math.PI*.38;
    const gb=batch();
    gb.box(0x465d38,0,.19,0,.46,.22,1.15);
    gb.box(0xc8be96,0,.09,0,.40,.06,1.10);
    for(let r=-.45;r<=.45;r+=.18)gb.box(0x2f4124,0,.32,r,.18,.07,.10);
    for(const lx of [-.28,.28])for(const lz of [-.35,.35])gb.box(0x3d5231,lx,.08,lz,.16,.14,.18);
    gb.box(0x465d38,0,.15,-.76,.34,.08,.48); // 下颌
    gb.finish(gatorG,"gatorBody");
    const jawPivot=new THREE.Group();jawPivot.position.set(0,.20,-.52);
    const jb=batch();jb.box(0x4d663e,0,.05,-.24,.32,.10,.48);
    for(const sx of [-.12,.12])jb.box(0xf2cf46,sx,.12,-.10,.06,.06,.07);
    for(let tx=-.12;tx<=.12;tx+=.08)jb.box(0xf4f0e4,tx,0,-.45,.035,.05,.035);
    jb.finish(jawPivot,"gatorJaw");gatorG.add(jawPivot);
    const tailPivot=new THREE.Group();tailPivot.position.set(0,.16,.56);
    const tb=batch();tb.box(0x435935,0,.02,.28,.30,.16,.56);tb.box(0x364a2a,0,.0,-.68*.0+.68,.18,.11,.42);
    tb.box(0x2f4124,0,.12,.25,.12,.06,.42);
    tb.finish(tailPivot,"gatorTail");gatorG.add(tailPivot);
    s.root.add(gatorG);s.gator={g:gatorG,jaw:jawPivot,tail:tailPivot};

    // 彩蛋 ②：高层天际线「五星通缉」招牌 (x=0, y=12.5, z=-43.5)
    const starFrame=new THREE.Group();starFrame.position.set(0,12.5,-43.5);starFrame.name="viceFiveStarWanted";
    const rimCyan=new THREE.Mesh(new THREE.BoxGeometry(9.46,1.92,.14),new THREE.MeshBasicMaterial({color:0x18f0ff}));
    rimCyan.position.z=-.05;starFrame.add(rimCyan);
    const rimPink=new THREE.Mesh(new THREE.BoxGeometry(9.32,1.80,.18),new THREE.MeshBasicMaterial({color:0xff2e88}));
    rimPink.position.z=-.02;starFrame.add(rimPink);
    const sfMat=new THREE.MeshBasicMaterial({color:0x10141e});
    const sfBack=new THREE.Mesh(new THREE.BoxGeometry(9.2,1.7,.24),sfMat);starFrame.add(sfBack);
    const sVerts=[];const sr0=.58,sr1=.26;
    for(let p=0;p<10;p++){const a=-Math.PI/2+p*Math.PI/5,r=p%2?sr1:sr0;sVerts.push(Math.cos(a)*r,Math.sin(a)*r);}
    const starShape=new THREE.Shape();starShape.moveTo(sVerts[0],sVerts[1]);
    for(let p=2;p<sVerts.length;p+=2)starShape.lineTo(sVerts[p],sVerts[p+1]);
    starShape.closePath();
    const starGeo=new THREE.ExtrudeGeometry(starShape,{depth:.12,bevelEnabled:false});
    s.viceStars=[];
    for(let i=0;i<5;i++){
      const sm=new THREE.Mesh(starGeo,new THREE.MeshBasicMaterial({color:0x2b3240}));
      sm.position.set(-3.2+i*1.6,0,.13);starFrame.add(sm);s.viceStars.push(sm);
    }
    s.root.add(starFrame);

    // 彩蛋 ③：Vice 夜间警用直升机 + 探照灯束 (y=24, z=-52, 远超轨道与视距碰撞)
    const chG=new THREE.Group();chG.name="vicePatrolChopper";chG.position.set(0,24,-52);
    const cb=batch();
    cb.box(0x1b2436,0,0,0,1.6,1.3,4.2);cb.box(0xeaf2f8,0,.05,0,1.66,.35,4.24);
    cb.box(0x5ec8e8,0,.22,1.6,1.35,.75,1.25);cb.box(0x1b2436,0,.25,-3.6,.35,.42,3.4);
    cb.box(0x28bfd4,0,.78,-5.1,.28,.95,.65);
    for(const sx of [-.68,.68]){cb.box(0x768290,sx,-.88,0,.1,.1,3.0);cb.box(0x768290,sx,-.65,.6,.08,.48,.08);cb.box(0x768290,sx,-.65,-.6,.08,.48,.08);}
    cb.finish(chG,"chopperHull");
    const mainRotor=new THREE.Group();mainRotor.position.set(0,.88,0);
    const rb=batch();rb.box(0x283240,0,0,0,7.2,.06,.24);rb.box(0x283240,0,0,0,.24,.06,7.2);rb.finish(mainRotor,"chopperMainRotor");
    chG.add(mainRotor);
    const tailRotor=new THREE.Group();tailRotor.position.set(.26,.78,-5.1);
    const trb=batch();trb.box(0xd6dee8,0,0,0,.05,1.35,.14);trb.box(0xd6dee8,0,0,0,.05,.14,1.35);trb.finish(tailRotor,"chopperTailRotor");
    chG.add(tailRotor);
    const redStrobe=new THREE.Mesh(new THREE.BoxGeometry(.22,.22,.22),new THREE.MeshBasicMaterial({color:0xff2855}));
    redStrobe.position.set(-.6,-.52,.8);chG.add(redStrobe);
    const blueStrobe=new THREE.Mesh(new THREE.BoxGeometry(.22,.22,.22),new THREE.MeshBasicMaterial({color:0x20d8ff}));
    blueStrobe.position.set(.6,-.52,.8);chG.add(blueStrobe);
    const beamMat=new THREE.ShaderMaterial({
      transparent:true,depthWrite:false,side:THREE.DoubleSide,blending:THREE.AdditiveBlending,fog:false,
      uniforms:{uOpacity:{value:0}},
      vertexShader:`varying vec2 vUv;varying vec3 vN,vV;
        void main(){
          vUv=uv;
          vec4 mv=modelViewMatrix*vec4(position,1.0);
          vN=normalize(normalMatrix*normal);vV=normalize(-mv.xyz);
          gl_Position=projectionMatrix*mv;
        }`,
      fragmentShader:`varying vec2 vUv;varying vec3 vN,vV;uniform float uOpacity;
        void main(){
          float fr=pow(abs(dot(normalize(vN),normalize(vV))),1.8);
          float vFade=smoothstep(0.0,0.55,vUv.y)*smoothstep(1.0,0.82,vUv.y);
          gl_FragColor=vec4(0.84,0.96,1.0,fr*vFade*uOpacity);
        }`
    });
    const beamCone=new THREE.Mesh(new THREE.CylinderGeometry(.18,3.8,22,16,1,true),beamMat);
    beamCone.position.set(0,-11.5,1.2);chG.add(beamCone);
    s.root.add(chG);
    s.chopper={g:chG,mainRotor,tailRotor,redStrobe,blueStrobe,beamCone,beamMat};

    // 车辆：保留 sedan/bus/schoolbus 与 |x|∈[19,27] 约束，升级为 Vice 低趴车与霓虹底盘+液压弹跳
    const types=["sedan","bus","sedan","schoolbus","sedan","bus"];
    const lowColors=[0xf43f7a,0x22d3ee,0xfacc15];
    types.forEach((type,i)=>{
      const g=new THREE.Group(),car=batch(),body=batch(),long=type!=="sedan",len=long?7.4:4.5,h=long?2.5:1.32;
      const color=type==="schoolbus"?0xf0b429:type==="bus"?0xeef6f8:lowColors[i%3];
      body.box(color,0,.62,0,1.88,1.02,len);
      body.box(color,0,long?1.8:1.15,long?0:.1,1.76,long?1.4:.62,long?len-.15:2.35);
      body.box(0x284b5c,0,h*.8,long?-len/2-.005:-1.12,1.5,long?.85:.42,.06);
      if(type==="bus"){
        body.box(0x18f0ff,0,.95,0,1.91,.16,len-.1);body.box(0xff2e88,0,.74,0,1.91,.14,len-.1);
      }else if(type==="schoolbus"){
        body.box(0xe03e7a,0,.92,0,1.91,.16,len-.1);
      }else{
        body.box(0xffffff,0,.64,0,1.90,.12,len-.2);
      }
      for(let side of [-1,1]){
        for(let z=long?-2.7:-.6;z<=(long?2.8:.8);z+=1.1)body.box(0x2e4e5c,side*.891,long?1.97:1.34,z,.035,long?.7:.36,long?.82:.9);
        for(let z of [-len*.31,len*.31])car.add("sphere",0x242728,side*.92,.38,z,.15,.37,.37);
        body.box(0xfff2b0,side*.6,.64,-len/2-.03,.32,.16,.04);body.box(0xff2e55,side*.6,.65,len/2+.03,.28,.14,.04);
      }
      body.box(type==="schoolbus"?0x3c3830:0xdce4ea,0,.78,-len/2-.04,1.5,.10,.06);
      car.finish(g,`vehicle:${type}:wheels`);
      const bodyMesh=body.finish(g,`vehicle:${type}`);
      if(type==="sedan"){
        const glowMesh=new THREE.Mesh(new THREE.PlaneGeometry(2.1,len+.3),new THREE.MeshBasicMaterial({color:i%2?0x22d3ee:0xf43f7a,transparent:true,opacity:.22,depthWrite:false,side:THREE.DoubleSide}));
        glowMesh.rotation.x=-Math.PI/2;glowMesh.position.y=.04;g.add(glowMesh);
        s.lights.push({mesh:glowMesh,threshold:.32,baseColor:new THREE.Color(i%2?0x22d3ee:0xf43f7a)});
      }
      const dir=i%2?1:-1;g.position.set((i<3?-1:1)*(dir===1?21:25),0,-40+i*17);g.rotation.y=dir===1?Math.PI:0;
      s.root.add(g);
      s.vehicles.push({g,body:bodyMesh,dir,speed:dir===1?4.8:5.6,type,phase:i*1.35,hydraulics:type==="sedan"});
    });

    // 日落到霓虹夜景颜色表 & 球场点光源
    s.viceColors=[0x2378b5,0xf28b50,0xb8337a,0x0b1026].map(c=>new THREE.Color(c));
    s.viceFogTint=new THREE.Color(0x3a2048);s.viceSkyColor=new THREE.Color();
    s.sky=s.root.getObjectByName("aibaSkyDome");if(s.sky){s.skyBase=s.sky.geometry.attributes.color.array.slice();s.skyVertex=new THREE.Color();}
    const lMag=new THREE.PointLight(0xff3898,0,26,1.3);lMag.position.set(-11,5.2,-3);s.root.add(lMag);s.realLights.push(lMag);
    const lCyn=new THREE.PointLight(0x28e8ff,0,26,1.3);lCyn.position.set(11,5.2,6);s.root.add(lCyn);s.realLights.push(lCyn);
  }
  /* ---------------- 雨天京都:嵌在町屋之间的社区球场 ----------------
     §2.1 先定空间再放物件。从中线往外分带(m):
       0~7.62 比赛面 → ~11.0 湿石板缓冲 → 11.0~11.7 侧沟 + 路缘
       → 11.7~13.3 抬高的檐下人行道 → 13.4 町屋立面 → ≥21 第二排错落屋顶。
     旧版首排房子甩在 x=±22、中间留 14m 空地,读起来是"广场里摆了几栋独栋",
     这正是计划书 §1 点名的问题。
     ⚠ 菜单环绕机位走 (18cos a, 8, 4.745+20 sin a) 的椭圆、高度只有 8m:
       椭圆内的屋脊必须压在 6.4m 以下,高体量只能放到椭圆外
       (|x|≥20,或 z≤-16.5 —— 椭圆最深只到 z=-15.26),否则菜单镜头会从屋顶里穿过去。 */
  const KY={
    wall:[0xb0a894,0xa2997f,0xbdb49e,0x968d7a,0xb5a993],   // 灰泥 / 土壁
    wood:[0x4a382a,0x553f2d,0x3d2e23,0x5e4632],            // 柱、格子、下見板
    tile:[0x38444a,0x313c42,0x414d52],                     // 瓦
    base:0x4b4943
  };
  /* 局部坐标:立面在 z=0、街在 +z、开间沿 x;rot 只取 0/±90/180,
     所以世界里仍然是轴对齐盒子,不多花三角形。slope>0 = 朝街那侧压低(檐口/屋面)。
     有了它,同一段立面代码能贴到四条街上,不必手写四套世界坐标(计划 §5"轻量布局描述")。
     ⚠ 合批的欧拉序是 XYZ(R=Rx·Ry·Rz),局部 X 轴倾斜没法和 ry 叠加,
       所以这里不给盒子 yaw,而是直接换算尺寸并按朝向选 rx / rz。 */
  function facing(bat,ox,oz,rot){
    const c=Math.round(Math.cos(rot)),sn=Math.round(Math.sin(rot));
    const put=(color,lx,ly,lz,w,h,d,slope=0)=>{
      const wx=ox+lx*c+lz*sn,wz=oz-lx*sn+lz*c;
      if(sn)bat.box(color,wx,ly,wz,d,h,w,0,0,sn>0?-slope:slope);
      else bat.box(color,wx,ly,wz,w,h,d,c>0?slope:-slope,0,0);
    };
    put.at=(lx,lz)=>[ox+lx*c+lz*sn,oz-lx*sn+lz*c];
    return put;
  }
  /* 一间町屋。相邻两间**共墙、不留缝**,所以整排读起来是连续街区而不是一排独栋;
     变化只发生在开间宽度、有没有二层、屋脊高度和瓦色上。 */
  function machiya(put,wput,cx,w,i,h1){
    const two=i%3!==1,D=6.8;
    const eave=(h1||2.82)+(i%2)*.12;
    const wallH=two?eave+1.96:eave+.5,ridge=wallH+(two?1:.72);
    const wall=KY.wall[i%5],wood=KY.wood[i%4],tile=KY.tile[i%3];
    put(wall,cx,wallH/2,-D/2,w,wallH,D);                        // 主体(与邻居共墙)
    put(KY.base,cx,.17,.1,w,.34,.46);                           // 墙脚石:墙和地面之间要有交代
    put(wood,cx,.82,.05,w,1.3,.12);                             // 下見板
    put(wood,cx,eave-.22,.04,w,.2,.14);                         // 一层楣
    const bays=Math.max(2,Math.round(w/1.5));
    for(let k=0;k<=bays;k++)put(wood,cx-w/2+k*w/bays,1.95,.08,.13,1.96,.17);   // 格子竖棂
    for(let k=0;k<3;k++)put(wood,cx,1.42+k*.52,.1,w-.08,.055,.13);
    if(two){
      put(tile,cx,eave+.3,1.04,w+.1,.16,2.2,.17);               // 一层深庇 → 檐下干燥带
      put(wood,cx,eave+.04,2.08,w+.1,.22,.15);
      put(wood,cx,wallH-.12,.04,w,.16,.13);
      for(let k=0;k<2;k++){
        const bx=cx-w*.2+k*w*.4;
        put(0x2b2924,bx,wallH-1.02,.05,w*.26,.8,.1);            // 虫籠窓
        for(let j=0;j<4;j++)put(wall,bx-w*.09+j*w*.06,wallH-1.02,.1,.045,.8,.07);
      }
    }
    // 屋面两坡;平屋没有深庇,直接让主屋面出挑到街上,形成更低的近处屋檐
    const fd=3.4+(two?0:1.9);
    put(tile,cx,ridge-fd*.167,-3.4+fd/2,w+.22,.19,fd,.34);
    put(tile,cx,ridge-.57,-5.1,w+.22,.19,3.5,-.34);
    put(tile,cx,ridge+.02,-3.4,w+.28,.2,.55);                   // 屋脊瓦
    if(i%4===0&&two)wput(0xc79a5c,cx,wallH-1.02,.13,w*.26,.72,.05);   // 少量二层亮灯,不是每间都亮
  }
  /* 沿一条街摆连续町屋:开间不等宽但首尾相接,立面有节奏、没有缝。 */
  function machiyaRun(s,put,wput,x0,x1,seed,h1){
    const span=x1-x0,n=Math.max(1,Math.round(span/3.8)),ws=[];let tot=0;
    for(let i=0;i<n;i++){const t=.72+s.r()*.56;ws.push(t);tot+=t;}
    let x=x0;
    for(let i=0;i<n;i++){const w=span*ws[i]/tot;machiya(put,wput,x+w/2,w,seed+i,h1);x+=w;}
  }
  /* 第二排只做体量:错落的屋脊 + 瓦顶,负责在首排屋顶之上补出厚度。
     不做门窗细节 —— 计划 §2.1 是先定空间,远处细节收益低还费三角形。 */
  function kyBlock(put,x0,x1,h,i){
    const cx=(x0+x1)/2,w=x1-x0,D=8.5,tile=KY.tile[i%3];
    put(KY.wall[i%5],cx,h/2,-D/2,w,h,D);
    put(tile,cx,h+.55,-D*.25,w+.3,.2,D*.5+.5,.36);
    put(tile,cx,h+.55,-D*.75,w+.3,.2,D*.5+.5,-.36);
    put(tile,cx,h+1.12,-D/2,w+.34,.22,.6);
  }
  /* 土塀:院墙也是连续界面的一部分,用来收住不需要建筑的一段街(§2.1)。 */
  function kyWall(put,x0,x1,h){
    const cx=(x0+x1)/2,w=x1-x0;
    put(0x6f6656,cx,h/2,-.3,w,h,.5);
    put(KY.base,cx,.16,-.26,w,.32,.74);
    put(KY.tile[1],cx,h+.09,-.3,w+.26,.15,.95,.14);
  }
  function rainTown(s,b){
    const warm=batch();                                  // 全场暖光合成一张 basic 网格 = 1 个 draw call
    const FACE=13.4,BACK=-16.4,FRONT=27.6;
    b.box(0x4a514d,0,-.14,2,132,.12,140);                // 湿沥青底
    /* ── 场外铺装:侧沟 + 抬高的檐下人行道。
       计划 §2.2 要求消除"统一宽边",而且高差要做成真的,不是画在贴图上。 */
    for(const side of [-1,1]){
      b.box(0x2c3639,side*11.32,-.02,5.6,.62,.1,44);      // 侧沟(常年积水,最暗的一条)
      b.box(0x7c7d74,side*11.75,.05,5.6,.26,.24,44);      // 路缘石
      b.box(0x62675f,side*12.15,.06,5.6,.62,.26,44);      // 人行道:淋得到雨的一半
      b.box(0x77766a,side*12.86,.06,5.6,.86,.26,44);      // 檐下干燥的一半(颜色发灰发浅)
    }
    b.box(0x585f5b,0,-.05,-14.8,29,.1,3.6);               // 球场贴图只画到 z=-13,背街前这段要补
    b.box(0x585f5b,0,-.05,25.4,29,.1,5);
    // ① 背街:篮筐正后方的连续町屋,只留一条 2.7m 窄巷
    const backPut=facing(b,0,BACK,0),backWarm=facing(warm,0,BACK,0);
    machiyaRun(s,backPut,backWarm,-24,.2,0);
    machiyaRun(s,backPut,backWarm,5.8,17.5,9);
    /* 節点 1:巷口的街角小店 —— 全场唯一的暖色锚点,也是"雨里生活还在继续"的落点。 */
    (()=>{
      const x0=.2,x1=3.1,cx=(x0+x1)/2,w=x1-x0;
      backPut(0xa79c85,cx,2.9,-3.4,w,5.8,6.8);
      backPut(0x24211d,cx,1.6,.07,w-.42,3.2,.1);                  // 敞开的店面:先是暗的
      backWarm(0xc59457,cx,2.24,.16,w-.66,1.5,.06);               // 店内只有上半亮:整块刷亮会读成发光墙
      backWarm(0xa8763f,cx,.9,.34,w-.9,.5,.5);                    // 柜台一线
      backWarm(0x6d5230,cx,.02,1.5,w-.3,.05,2.6);                 // 灯光洒到湿地面上的一小片
      backPut(0x8a3f34,cx,2.86,.5,w-.24,.66,1.2);                 // 暖簾
      backPut(KY.tile[0],cx,3.42,1.05,w+.22,.16,2.3,.2);          // 雨棚
      backPut(0x33302a,cx,4.55,.06,w,.86,.18);                    // 招牌
      backPut(0x4a382a,x1-.34,3.62,.42,.1,1.1,.1);
      backWarm(0xd79a55,x1-.34,3.12,.42,.3,.5,.3);                // 灯笼
      backPut(KY.tile[1],cx,5.9,-2.2,w+.26,.19,5,.3);
      backPut(KY.tile[1],cx,5.9,-5.4,w+.26,.19,3.4,-.34);
    })();
    // 窄巷:两侧山墙 + 巷底横向建筑,视线不会一眼穿到世界尽头(计划 §A"巷尾必须有终点")
    b.box(0x574f42,4.45,-.05,-21,2.7,.1,9.2);                     // 巷底石板
    b.box(0x2f3639,4.45,-.02,-21,.5,.08,9.2);                     // 巷心排水沟,接到球场侧沟
    for(const [wx,dir] of [[3.28,1],[5.62,-1]]){
      b.box(0x9d947f,wx,3.1,-21,.34,6.2,9.2);
      b.box(KY.tile[0],wx+dir*.42,6.32,-21,1.1,.18,9.4,0,0,dir*.3);
    }
    // ② 第二排:错落更高的屋顶,压在首排之上补厚度;顺手把巷子封住
    const midPut=facing(b,0,-25.6,0);
    [[-27,-19.4,9.2],[-19.4,-12.3,11],[-12.3,-5.6,8.2],[-5.6,1.3,11.4],[1.3,8.6,8.8],[8.6,18,10.2]]
      .forEach(([a,c,h],i)=>kyBlock(midPut,a,c,h,i));
    /* 巷尾:一扇亮着的门 + 一盏灯。窄而暗,巷子才有纵深;
       整片刷亮会变成"巷底有块发光板",反而把纵深压平。 */
    b.box(0x3b3128,4.45,2.9,-25.5,2.6,.5,.36);
    b.box(0x241f1a,4.45,1.35,-25.48,1.7,2.3,.1);
    warm.box(0xb98a4e,4.45,1.28,-25.42,1.02,1.9,.06);
    warm.box(0xd79a55,3.32,2.35,-25.36,.26,.42,.26);
    warm.box(0x6a5130,4.45,.02,-24.5,1.5,.05,1.9);                // 门口洒到巷底的光
    // ③ 更远的第三排:只给天际线厚度,28~68m 的雾会把它压成剪影
    const farPut=facing(b,0,-35.4,0);
    [[-25,-14.5,12],[-14.5,-3.6,10.4],[-3.6,7.4,13.2],[7.4,17,11]].forEach(([a,c,h],i)=>kyBlock(farPut,a,c,h,i+3));
    /* ④ 两侧首排:立面收到边线外 5.8m,只在入口处断开。
       局部 x 沿街,左排 rot=+90°(局部 x = 世界 -z),右排 rot=-90°(局部 x = 世界 +z)。 */
    const leftPut=facing(b,-FACE,0,Math.PI/2),leftWarm=facing(warm,-FACE,0,Math.PI/2);
    machiyaRun(s,leftPut,leftWarm,-21,-8.4,17);                   // 世界 z 21 → 8.4
    machiyaRun(s,leftPut,leftWarm,-5.2,9.8,21);                   // 世界 z 5.2 → -9.8(主立面)
    machiyaRun(s,leftPut,leftWarm,13.4,16.4,26);                  // 转角回到背街
    kyWall(leftPut,-28,-21,2.15);
    const rightPut=facing(b,FACE,0,-Math.PI/2),rightWarm=facing(warm,FACE,0,-Math.PI/2);
    machiyaRun(s,rightPut,rightWarm,-16.4,-3.2,29);               // 世界 z -16.4 → -3.2
    machiyaRun(s,rightPut,rightWarm,.4,14,34);
    kyWall(rightPut,14,28,2.15);
    // ⑤ 场后端:低矮的背面街区,把菜单环绕的另一半也收住
    const frontPut=facing(b,0,FRONT,Math.PI),frontWarm=facing(warm,0,FRONT,Math.PI);
    machiyaRun(s,frontPut,frontWarm,-16,-3.4,39);
    machiyaRun(s,frontPut,frontWarm,-.6,16,44);
    // 侧后方第二排:高体量只能放在菜单椭圆之外(|x|≥20)
    const leftBack=facing(b,-21.6,0,Math.PI/2),rightBack=facing(b,21.6,0,-Math.PI/2);
    [[-19,-11,7.8],[-11,-3,9.4],[-3,5.4,8.2],[5.4,14,10]].forEach(([a,c,h],i)=>kyBlock(leftBack,a,c,h,i+1));
    [[-17,-9,9.2],[-9,-1,7.6],[-1,7,10.4],[7,15,8.4]].forEach(([a,c,h],i)=>kyBlock(rightBack,a,c,h,i+4));
    /* ⑥ 三个入口:人行道断开成踏步、侧沟上架石板 —— 玩家从哪儿进场是看得见的。 */
    for(const [ex,ez,w] of [[-11.9,-11.6,3.4],[12.1,-1.4,3.4],[-11.9,6.8,3]]){
      const dir=Math.sign(ex);
      b.box(0x7f8078,ex,.09,ez,1.9,.3,w);                         // 过沟石板
      b.box(0x6d6f68,ex-dir*1.5,.05,ez,1.3,.22,w);                // 缓坡踏步
      b.box(0x8a8b82,ex+dir*1.5,.12,ez,1.2,.34,w);
    }
    /* 節点 3:靠墙的自行车与伞架(计划 §A)。全部贴在 +x 人行道内侧,不进跑动区。 */
    for(let i=0;i<5;i++){
      const z=-11.6+i*1.2,x=12.9;
      b.box(0x3b4a52,x,.62,z,.46,.06,1.5);
      for(const dz of [-.56,.56])b.box(0x2b2f33,x,.34,z+dz,.07,.66,.66);
      b.box(0x8d8f8a,x-.06,.96,z-.5,.5,.06,.07);
      b.box(i%2?0x7a4b3c:0x35506a,x,.86,z+.16,.32,.2,.42);
    }
    b.box(0x53483a,13,.5,-4.2,.4,1,.86);                          // 伞架
    for(let i=0;i<6;i++)b.box([0x2f3f52,0x6d4a44,0x3f5a4a][i%3],13+(i%2?-.09:.09),1.16,-4.5+i*.12,.06,1.3,.06,0,0,.12);
    // 自动販売機:雨夜街角最可信的一块暖光
    b.box(0x2b3138,12.86,.9,1.4,.72,1.8,.66);
    warm.box(0xdda765,12.5,1.06,1.4,.06,1.32,.5);
    /* 行灯:两个入口各一盏。s.lights 在雨天由 update() 常亮。 */
    for(const [lx,lz] of [[-11.86,-11.6],[12.16,-1.4]]){
      b.box(0x2f3733,lx,1.75,lz,.14,3.5,.14);
      b.box(0x2f3733,lx,3.44,lz,.36,.16,.36);
      warm.box(0xd9a468,lx,3.06,lz,.3,.5,.3);
    }
    /* 树按团块长在墙角与巷口,不再沿边线等距排一圈(计划 §2.1)。
       都种在立面之后的空档里,树冠从屋顶后面探出来。 */
    /* ⚠ 树必须种在立面的**豁口**里:种到房子后面时只有树冠越过屋脊,
       画面上就是一团悬空的叶子(计划验收明确禁止"物体漂浮")。
       三处豁口:世界 z∈[5.2,8.4] 与 z∈[-13.4,-9.8](左)、z∈[-3.2,0.4](右)。 */
    tree(s,b,-15.2,6.9,"maple",1);tree(s,b,-16.8,7.8,"maple",.82);
    tree(s,b,-15.6,-11.4,"bamboo",.95);tree(s,b,-17,-12.4,"bamboo",.8);
    tree(s,b,15.4,-1.5,"bamboo",.95);tree(s,b,16.7,-2.6,"bamboo",.78);
    // 墙脚植栽:成组靠墙,不撒满
    for(let i=0;i<7;i++){
      const t=i/6,x=-12.9+(i%2)*.16,z=-6.6+t*4.4;
      b.box(0x5d5346,x,.22,z,.5,.44,.5);b.add("blob",0x486b45,x,.6,z,.34,.3,.34);
    }
    const glow=warm.finish(s.root,"kyotoWarmGlow",true);
    if(glow){glow.material.color.setScalar(.9);s.lights.push({mesh:glow,threshold:.5});}
  }
  /* ---------------- 湘南海岸高校球场 ----------------
     ⚠ 2026-09-10 重构:海岸带从"球场左侧(-x)"整体转到**篮筐正后方**,沿 x 横着铺。
     原因是投篮机位顺着球场长轴看 —— 侧面的东西基本进不了画框,上一版把
     防波堤 / 铁道 / 电线杆全摆在 x=-19 一线,玩家真正看到的只有一条灰带。
     现在从球场往 -z 依次是:
       人行道(抬高 .19) → 沿海公路 → 电线杆与架空线 → 铁道 → 低护栏 → 沙滩 → 海
     于是电车**横穿画框**从篮板后面驶过,电线与钢轨也横着切过背景 —— 这是本图的骨架。
     校园压在 +x(校舍 + 铁丝网),-x 是校门、围墙和自行车棚,构成"放学后"的另一半。 */
  function shonan(s,b){
    const R=s.r,M=s.mobile;
    const WALK_Z=-14.4,ROAD_Z=-18,POLE_Z=-21,RAIL_Z=-23.4,GUARD_Z=-26.4,SEA_Y=-.45,SHORE_Z=-40;
    b.box(0x9a9e97,0,-.13,4,170,.12,90);          // 球场与校园地面(只铺到沙滩之前)

    /* ---- 海:直接摆在篮筐后方,水线压在 -44 ---- */
    const sea=new THREE.Mesh(new THREE.PlaneGeometry(620,520),
      new THREE.MeshLambertMaterial({color:0x2f6c8c}));
    sea.rotation.x=-Math.PI/2;sea.position.set(0,SEA_Y,SHORE_Z-258);sea.name="shonanSea";
    s.root.add(sea);s.ocean=sea;
    /* 沙滩:从护栏一路缓降到水线。分几条带做出湿沙/干沙的色差(§2.5 磨损要有成因)。 */
    /* 沙滩几乎和场地同高(只缓降 0.2m)。压得越低反而露得越晚 —— 见护栏那条注释。 */
    for(let i=0;i<5;i++){
      const z0=GUARD_Z-1.4-i*2.4,t=i/4;
      b.box(i%2?0xdcd3ba:0xd5cbb1,0,-.05-t*.05,z0,180,.12,2.5);
    }
    b.box(0xc9bda1,0,-.14,SHORE_Z+4.6,180,.12,9);                     // 中段沙
    b.box(0xbcae92,0,-.22,SHORE_Z+1.2,180,.12,4.4);                   // 湿沙
    /* 浪线:横向长条,update 里整体朝岸推移 */
    const waves=batch();
    for(let i=0;i<(M?10:18);i++)for(let j=0;j<4;j++)
      waves.box(0xbcd8dc,-70+i*16+(j%2)*7,SEA_Y+.06,SHORE_Z-j*13-R()*5,11+R()*10,.02,.11+R()*.16);
    s.wave=waves.finish(s.root,"shonanFoam");
    // 消波块:堆在水线附近的两处,不是连成一条墙
    for(const cx of [-31,26]){
      for(let k=0;k<(M?5:9);k++){
        const px=cx+(R()-.5)*13,pz=SHORE_Z+1.5+(R()-.5)*5,py=-.35+R()*.6;
        for(let t=0;t<3;t++)b.box(0x9a978d,px,py,pz,1.6,.52,.52,R()*3,R()*3,R()*3);
      }
    }

    /* ---- 人行道 + 低栏:球场与公路之间 ---- */
    b.box(0x8f938c,0,.06,WALK_Z,170,.26,1.9);                          // 抬高的人行道
    b.box(0x7c8079,0,.05,WALK_Z-1.05,170,.24,.24);                     // 路缘
    for(let x=-60;x<60;x+=2.4)b.box(0x9aa39c,x,.62,WALK_Z-1.2,.09,.86,.09);   // 护栏立柱
    for(const y of [1.02,.62])b.box(0x9aa39c,0,y,WALK_Z-1.2,170,.07,.07);

    /* ---- 沿海公路(沿 x 横穿画框)---- */
    b.box(0x4a4f52,0,-.04,ROAD_Z,180,.08,5.2);
    for(let x=-72;x<72;x+=5)b.box(0xd8d3bc,x,.012,ROAD_Z,2.1,.012,.10);        // 中线虚线
    for(const dz of [-2.5,2.5])b.box(0xd8d3bc,0,.012,ROAD_Z+dz,180,.012,.12);  // 边线
    b.box(0x8c8f88,0,.03,ROAD_Z+2.85,180,.14,.5);                              // 路肩牙

    /* ---- 铁道:枕木与钢轨都沿 x ---- */
    b.box(0x6b6459,0,.10,RAIL_Z,180,.20,4);                                    // 道砟路基
    for(let x=-86;x<86;x+=.78)b.box(0x554a3d,x,.21,RAIL_Z,.26,.09,2.9);        // 枕木
    for(const dz of [-.72,.72])b.box(0x8e9297,0,.29,RAIL_Z+dz,180,.10,.11);    // 钢轨
    b.box(0x7d817a,0,.32,RAIL_Z+2.6,180,.2,.22);                               // 铁道侧的矮挡

    /* ---- 电线杆 + 架空线(核心锚点):沿 x 排,横着切过背景 ---- */
    const poles=[];
    for(let i=0;i<(M?7:11);i++){
      const x=-72+i*15,h=9.6+R()*1.5;
      b.box(0x8d8577,x,h/2,POLE_Z,.30,h,.30);
      for(const [ay,aw] of [[h-.5,2.6],[h-1.5,2.0]])b.box(0x6f675c,x,ay,POLE_Z,.13,.11,aw);
      for(const [dz,ly] of [[-1.1,.34],[1.1,.34],[0,1.34]])b.box(0x51595c,x,h-ly,POLE_Z+dz,.13,.28,.13);
      poles.push({x,h});
    }
    // One indexed tube per whole span. All cross-sections share vertices, so
    // antialiasing cannot expose gaps between independent rotated sticks.
    const cableGroup=new THREE.Group();cableGroup.name="shonanCables";
    const cableMat=new THREE.MeshLambertMaterial({color:0x2f3438});
    let spanCount=0;
    for(let i=0;i+1<poles.length;i++){
      const a=poles[i],c=poles[i+1];
      for(const [dz,ly] of [[-1.1,.34],[1.1,.34],[0,1.34]]){
        class SagCable extends THREE.Curve{
          getPoint(t,target=new THREE.Vector3()){
            return target.set(a.x+(c.x-a.x)*t,
              a.h+(c.h-a.h)*t-ly-4*.65*t*(1-t),POLE_Z+dz);
          }
        }
        const mesh=new THREE.Mesh(new THREE.TubeGeometry(new SagCable(),32,.045,5,false),cableMat);
        mesh.name="shonanCableSpan";
        mesh.userData.ends=[[a.x,a.h-ly,POLE_Z+dz],[c.x,c.h-ly,POLE_Z+dz]];
        cableGroup.add(mesh);spanCount++;
      }
    }
    cableGroup.userData.spans=spanCount;
    // Shared static material; retain welded tube geometry while merging draws.
    if(window.AIBAModelDetail)AIBAModelDetail.batch(cableGroup);
    s.root.add(cableGroup);
    /* 低护栏:铁道与沙滩之间。⚠ 高度必须压住 —— 投篮机位眼高 2.3m、护栏在 28m 外,
       一道 0.86m 的横杆会把它后面 18m 的沙滩整片挡在视线下方(算式:
       ray_y = 2.3 - d·(2.3-h)/28,地面 y≈-0.1 要到 d≈46m 才露出来)。
       压到 0.6m 之后沙滩从 z≈-35 就开始露,海也早 6m 出现。 */
    for(let x=-70;x<70;x+=2.6)b.box(0x9aa39c,x,.30,GUARD_Z,.09,.60,.09);
    for(const y of [.56,.30])b.box(0x9aa39c,0,y,GUARD_Z,170,.06,.06);

    /* ---- 校舍(边界气质:校园),压在 +x ---- */
    const SCH_X=20;
    /* 校舍在公路的**内陆一侧**(z>-13),否则会压在新的沿海道路/铁道上。
       段位刻意不等距:17.5~26.5 之间留出校门前的空档 —— QA 的 wide 机位 (20,12,24)
       正好落在这里,不然整个画面会被校舍的墙糊死。 */
    const SEGS=M?[-5,10]:[-5,10,34];
    for(let seg=0;seg<SEGS.length;seg++){
      const z=SEGS[seg],h=11.5,w=13;
      b.box(0xcfcabb,SCH_X,h/2,z,w,h,15);
      b.box(0xb6b1a2,SCH_X,h+.35,z,w+.5,.7,15.5);
      for(let f=0;f<3;f++){
        const fy=1.9+f*3.4;
        b.box(0x9aa39c,SCH_X-w/2-.05,fy-.95,z,.12,.18,15);
        b.box(0xdad5c6,SCH_X-w/2-.6,fy-1.5,z,1.3,.18,15);
        for(let dz=-6.2;dz<=6.2;dz+=1.55){
          b.box(0x5b7480,SCH_X-w/2+.02,fy,z+dz,.07,1.5,1.32);
          b.box(0xe6e2d4,SCH_X-w/2+.01,fy+.86,z+dz,.09,.16,1.4);
        }
      }
      if(seg===1){for(let f=0;f<3;f++)b.box(0x8f8a7d,SCH_X-w/2-1.3,1.9+f*3.4,z+7.4,1.5,3.2,.3);}
    }
    b.box(0xb9b3a4,SCH_X-9.5,1.6,20,3.6,3.2,5);                        // 器材间
    b.box(0x7d786c,SCH_X-9.5,3.35,20,4,.35,5.4);
    b.box(0x4e5a52,SCH_X-11.35,1.5,20,.12,2.4,1.6);
    for(let i=0;i<(M?4:7);i++)tree(s,b,SCH_X-10.1+R()*2,-10+i*9+R()*3,i%3?"street":"palm",.85+R()*.3);

    /* ---- -x 一侧:校门 + 围墙 + 自行车棚(计划 §E 的三个节点)---- */
    const GX=-13.4;
    const wallRun=(z0,z1)=>{
      b.box(0xc7c2b2,GX,1.1,(z0+z1)/2,.4,2.2,z1-z0);                   // 校园围墙
      b.box(0x9c9789,GX,2.28,(z0+z1)/2,.62,.16,z1-z0);
      b.box(0x8b8779,GX,.16,(z0+z1)/2,.66,.32,z1-z0);
    };
    wallRun(-13.2,-2.6);wallRun(3.4,15);wallRun(17,27);
    /* 節点 1:校门 —— 两根门柱 + 校名牌 + 敞开的门扇,放学的人从这里出去 */
    for(const dz of [-2.6,3.4]){
      b.box(0xd6d1c0,GX,1.55,dz,.72,3.1,.72);
      b.box(0x9c9789,GX,3.2,dz,.86,.22,.86);
    }
    b.box(0xe4dfcd,GX-.05,2.5,.4,.18,1.05,4.6);                        // 门楣校名牌
    b.box(0x54606a,GX-.02,.9,-1.9,.1,1.8,1.3);                         // 半开的门扇
    b.box(0x54606a,GX-.02,.9,2.7,.1,1.8,1.3);
    for(let k=0;k<4;k++)b.box(0xbdb7a6,GX+1.1+k*.5,.06+k*.05,.4,.5,.16+k*.1,4.4);  // 门内台阶
    /* 節点 2:自行车棚 —— 顶棚 + 两排车,靠着围墙 */
    b.box(0x8f8a7d,GX+2.3,2.28,9.2,3.6,.16,9,0,0,.08);
    for(const dz of [5.2,13.2])for(const dx of [.9,3.7])b.box(0x6f6a5f,GX+dx,1.14,dz,.12,2.28,.12);
    for(let i=0;i<8;i++){
      const z=5.4+i*1.05,x=GX+1.9+(i%2)*1.5;
      b.box(0x3b4a52,x,.62,z,1.5,.06,.46);
      for(const dx of [-.58,.58])b.box(0x2b2f33,x+dx,.34,z,.66,.66,.07);
      b.box(i%2?0x7a4b3c:0x35506a,x-.15,.86,z,.42,.2,.34);
    }
    /* 節点 3:堤边休息点 —— 自动販売機 + 两条长椅(长椅由人群系统摆,上面真的有人坐,
       见 spectators.js 的 benchDefs["shonanCoast"])。 */
    b.box(0x2b3138,-8.4,.95,WALK_Z+.2,.74,1.9,.66);
    // 亮面朝球场(+z),不是朝海 —— 朝海那面玩家永远看不到。
    const warm=batch();warm.box(0xdda765,-8.4,1.1,WALK_Z+.55,.54,1.3,.06);
    const glow=warm.finish(s.root,"shonanVending",true);
    if(glow){glow.material.color.setScalar(.8);s.lights.push({mesh:glow,threshold:.5});}

    /* ---- 铁丝网:校园那一侧与 +z 端,海那侧留给护栏 ---- */
    const FX=10.6,FZ0=-13.2,FZ1=26,FH=4;
    const post=(x,z)=>b.box(0x6c7169,x,FH/2,z,.10,FH,.10);
    for(let z=FZ0;z<=FZ1;z+=2.6)post(FX,z);
    for(const y of [FH,FH*.52,.16])b.box(0x7e837a,FX,y,(FZ0+FZ1)/2,.07,.07,FZ1-FZ0);
    for(let x=-FX;x<=FX;x+=2.6)post(x,FZ1);
    for(const y of [FH,FH*.52,.16])b.box(0x7e837a,0,y,FZ1,FX*2,.07,.07);
    const cv=document.createElement("canvas");cv.width=cv.height=64;
    const g2=cv.getContext("2d");g2.strokeStyle="rgba(214,220,214,.85)";g2.lineWidth=3;
    for(let i=-64;i<128;i+=16){g2.beginPath();g2.moveTo(i,0);g2.lineTo(i+64,64);g2.stroke();
      g2.beginPath();g2.moveTo(i,64);g2.lineTo(i+64,0);g2.stroke();}
    const tex=new THREE.CanvasTexture(cv);tex.wrapS=tex.wrapT=THREE.RepeatWrapping;tex.name="shonanMesh";
    const cage=new THREE.Group();
    const panel=(w,h,x,y,z,ry)=>{
      const t=tex.clone();t.needsUpdate=true;t.wrapS=t.wrapT=THREE.RepeatWrapping;t.repeat.set(w/1.7,h/1.7);
      const m=new THREE.Mesh(new THREE.PlaneGeometry(w,h),
        new THREE.MeshBasicMaterial({map:t,transparent:true,opacity:.46,side:THREE.DoubleSide,depthWrite:false}));
      m.position.set(x,y,z);m.rotation.y=ry;cage.add(m);
    };
    panel(FZ1-FZ0,FH,FX,FH/2,(FZ0+FZ1)/2,Math.PI/2);
    panel(FX*2,FH,0,FH/2,FZ1,0);
    cage.name="shonanFence";s.root.add(cage);s.cage=cage;

    /* ---- 电车:两节编成,湘南色。车身沿 z 建好之后整体 yaw 90°,于是沿 x 行驶。 ---- */
    const trainG=new THREE.Group();
    const tb=batch(),CAR=17.4,GAP=.7;
    for(let c=0;c<2;c++){
      const z0=c*(CAR+GAP);
      tb.box(0xd8d4c6,0,2.05,z0,2.9,3.0,CAR);
      tb.box(0xe07b28,0,1.42,z0,2.94,1.05,CAR+.02);
      tb.box(0x2f6b3f,0,.72,z0,2.94,.62,CAR+.02);
      tb.box(0x394046,0,.30,z0,2.6,.5,CAR-1.2);
      for(const dz of [-CAR/2+.9,CAR/2-.9])
        for(const dx of [-1.1,1.1])tb.add("blob",0x22262a,dx,.34,z0+dz,.36,.34,.36);
      for(let w=-CAR/2+2.1;w<CAR/2-1.4;w+=2.35)
        for(const dx of [-1.47,1.47])tb.box(0x4a6b78,dx,2.35,z0+w,.04,1.15,1.55);
      tb.box(0x3d5a66,0,2.35,z0-CAR/2-.01,2.2,1.2,.05);
      tb.box(0x9aa0a4,0,3.58,z0,1.5,.16,CAR-3);
      tb.box(0x6d7378,0,3.95,z0+CAR*.28,.9,.62,.10);
    }
    tb.finish(trainG,"shonanTrain");
    trainG.rotation.y=Math.PI/2;                    // 车身长度从 z 转到 x
    trainG.position.set(120,.32,RAIL_Z);trainG.visible=false;s.root.add(trainG);
    /* ⚠ 发车间隔必须构建期预生成:world-places.test.mjs 断言环境动画期间
       Math.random 调用数为 0,在 update 里摇随机数会直接把那条打红。 */
    const gaps=[];for(let i=0;i<6;i++)gaps.push(14+R()*20);
    s.train={g:trainG,axis:"x",t:-(3+R()*7),gaps,gi:0,speed:20,from:118,to:-128,len:CAR*2+GAP};

    /* ---- 远景:江之岛式的小岛压在海平线上,不抢锚点 ---- */
    // 小岛推到画框左侧,别正好压在篮板后面
    b.add("blob",0x6d7f86,-96,2.2,SHORE_Z-96,11,4.4,8);
    b.add("blob",0x5d6f76,-84,1.6,SHORE_Z-88,6,2.6,5);
    b.add("blob",0x50624f,-96,4.6,SHORE_Z-96,6.2,1.8,4.4);
    for(let i=0;i<3;i++)b.add("blob",0x84969a,58+i*38,1.6+i*1.2,SHORE_Z-120-i*30,13+i*7,2.8+i*1.6,8+i*4);
  }
  /* ---------------- 地中海半岛海岸球场 ----------------
     文档 Scene 02。锚点:**蓝海 + 白色建筑**(只此一个,不再加别的奇观)。
     ⚠ 空间安排吸取了湘南的教训:投篮机位顺着球场长轴看,摆在"侧面"的东西
     基本进不了画框。所以海放在**篮筐正后方**(文档允许"主篮筐可朝向海湾或海天线"),
     白色村落压在 +x 与身后,-x 留给石墙与崖边橄榄树。
     边界气质(文档):石墙 + 海崖 + 建筑 —— 没有一段是围栏。 */
  function makeConcretePBRMaps(){
    /* 生成可无缝平铺的沥青/水泥 PBR 法线贴图 + 粗糙度贴图:
       让逆光下的水泥球场呈现真实的碎石颗粒掠射微高光与粗糙度起伏，彻底告别"平贴图"塑料感 */
    const S=256,h=new Float32Array(S*S),rr=rng(71943);
    // 多频无缝骨料高度场
    for(let i=0;i<S*S;i++)h[i]=rr()*.55;
    // 叠加微米级细砂砾骨料(极细颗粒,绝不显大鹅卵石凸起)
    for(let k=0;k<700;k++){
      const cx=rr()*S,cy=rr()*S,rad=.8+rr()*1.4,amp=(rr()-.45)*.38;
      const r0=Math.ceil(rad);
      for(let dy=-r0;dy<=r0;dy++)for(let dx=-r0;dx<=r0;dx++){
        const d2=dx*dx+dy*dy;if(d2>rad*rad)continue;
        const x=((Math.floor(cx)+dx)%S+S)%S,y=((Math.floor(cy)+dy)%S+S)%S;
        h[y*S+x]+=amp*(1-d2/(rad*rad));
      }
    }
    const nCv=document.createElement("canvas");nCv.width=S;nCv.height=S;
    const nCtx=nCv.getContext("2d"),nImg=nCtx.createImageData(S,S);
    const rCv=document.createElement("canvas");rCv.width=S;rCv.height=S;
    const rCtx=rCv.getContext("2d"),rImg=rCtx.createImageData(S,S);
    const strength=1.25;
    for(let y=0;y<S;y++)for(let x=0;x<S;x++){
      const xm=(x-1+S)%S,xp=(x+1)%S,ym=(y-1+S)%S,yp=(y+1)%S;
      const dx=(h[y*S+xp]-h[y*S+xm])*strength;
      const dy=(h[yp*S+x]-h[ym*S+x])*strength;
      const inv=1/Math.hypot(dx,dy,1);
      const o=(y*S+x)*4;
      nImg.data[o]=Math.round((-dx*inv*.5+.5)*255);
      nImg.data[o+1]=Math.round((-dy*inv*.5+.5)*255);
      nImg.data[o+2]=Math.round((inv*.5+.5)*255);
      nImg.data[o+3]=255;
      // 粗糙度:颗粒凸起处略光滑(0.72)在逆光下泛微光,凹孔处更糙(0.95)
      const rv=Math.round(THREE.MathUtils.clamp(.92-h[y*S+x]*.26,.70,.96)*255);
      rImg.data[o]=rImg.data[o+1]=rImg.data[o+2]=rv;rImg.data[o+3]=255;
    }
    nCtx.putImageData(nImg,0,0);rCtx.putImageData(rImg,0,0);
    const normalMap=new THREE.CanvasTexture(nCv);
    const roughnessMap=new THREE.CanvasTexture(rCv);
    for(const t of [normalMap,roughnessMap]){
      t.wrapS=t.wrapT=THREE.RepeatWrapping;t.repeat.set(44,54);
      t.anisotropy=Math.min(8,renderer.capabilities.getMaxAnisotropy());
    }
    return {normalMap,roughnessMap};
  }
  function makeWaterNormalMap(){
    /* 生成 512x512 无缝平铺的真实海浪切线空间法线贴图(多方向毛细波+交叉浪纹)，
       配合着色器 3 层不同速度与尺度的 UV 滚动，产生电影级锐利波光粼粼碎光 */
    const S=256,h=new Float32Array(S*S),tau=Math.PI*2,rr=rng(55421);
    // 多频无缝随机相干噪声 + 微幅方向涌浪，彻底消除规则斜纹网格感
    const gridN=(freq)=>{
      const g=new Float32Array(freq*freq);
      for(let i=0;i<g.length;i++)g[i]=rr();
      return (u,v)=>{
        const x=u*freq,y=v*freq,x0=Math.floor(x)%freq,y0=Math.floor(y)%freq;
        const x1=(x0+1)%freq,y1=(y0+1)%freq,fx=x-Math.floor(x),fy=y-Math.floor(y);
        const sx=fx*fx*(3-2*fx),sy=fy*fy*(3-2*fy);
        const a=g[y0*freq+x0],b=g[y0*freq+x1],c=g[y1*freq+x0],d=g[y1*freq+x1];
        return (a+(b-a)*sx)+(c-a+(a-b-c+d)*sx)*sy;
      };
    };
    const n4=gridN(4),n8=gridN(8),n16=gridN(16),n32=gridN(32),n64=gridN(64);
    for(let y=0;y<S;y++){
      const v=y/S;
      for(let x=0;x<S;x++){
        const u=x/S;
        // 轻微横拉(v方向频率更高)，贴合远眺海面时的横向碎波形态
        let val=n4(u,v)*0.42+n8(u,(v*1.5)%1)*0.30+n16(u,(v*2)%1)*0.18+n32(u,v)*0.10+n64(u,v)*0.05;
        val+=Math.sin(tau*(u*1+v*3)+0.5)*0.045+Math.sin(tau*(-u*2+v*5)+1.9)*0.03;
        h[y*S+x]=val;
      }
    }
    const cv=document.createElement("canvas");cv.width=S;cv.height=S;
    const ctx=cv.getContext("2d"),img=ctx.createImageData(S,S);
    const scale=5.5;
    for(let y=0;y<S;y++)for(let x=0;x<S;x++){
      const xm=(x-1+S)%S,xp=(x+1)%S,ym=(y-1+S)%S,yp=(y+1)%S;
      const dx=(h[y*S+xp]-h[y*S+xm])*scale;
      const dy=(h[yp*S+x]-h[ym*S+x])*scale;
      const inv=1/Math.hypot(dx,dy,1);
      const o=(y*S+x)*4;
      img.data[o]=Math.round((-dx*inv*.5+.5)*255);
      img.data[o+1]=Math.round((-dy*inv*.5+.5)*255);
      img.data[o+2]=Math.round((inv*.5+.5)*255);
      img.data[o+3]=255;
    }
    ctx.putImageData(img,0,0);
    const tex=new THREE.CanvasTexture(cv);
    tex.wrapS=tex.wrapT=THREE.RepeatWrapping;
    tex.anisotropy=Math.min(8,renderer.capabilities.getMaxAnisotropy());
    return tex;
  }
  function med(s,b){
    /* 洛杉矶天使之门公园(Angels Gate Park)写实海崖球场:
       Nubis 风格 Perlin-Worley 锐利体积云蓝天 + 三层滚动海浪法线贴图 GGX 碎光太平洋 + 摄影起伏草坡与 3D 草簇 + 卡塔利娜岛 */
    const R=s.r,M=s.mobile;
    const CLIFF_Z=-14.2;
    const sunDir=new THREE.Vector3(8,19,-40).normalize();

    /* ---- 1) 澄澈加州深蓝晴空 + Perlin-Worley 体积云 Shader ----
       关键原理(参考 Horizon Zero Dawn / Nubis):
       纯 Perlin 会糊成一团灰雾;用 Worley 细胞噪声做膨胀云团轮廓(billowing) + 高频边缘侵蚀 +
       Beer-Lambert 消光与 Powder 糖粉散射，同时保留 70% 清透饱和的太平洋钴蓝天空 */
    const skyGeo=new THREE.SphereGeometry(110,48,32);
    const skyMat=new THREE.ShaderMaterial({
      side:THREE.BackSide,depthTest:false,depthWrite:false,fog:false,
      uniforms:{uTime:{value:0},uSunDir:{value:sunDir.clone()}},
      vertexShader:`
        varying vec3 vDir;
        void main(){
          vDir=normalize(position);
          vec4 wp=modelMatrix*vec4(position,1.0);
          gl_Position=projectionMatrix*viewMatrix*wp;
        }`,
      fragmentShader:`
        uniform float uTime;
        uniform vec3 uSunDir;
        varying vec3 vDir;
        vec2 hash2(vec2 p){
          p=vec2(dot(p,vec2(127.1,311.7)),dot(p,vec2(269.5,183.3)));
          return fract(sin(p)*43758.5453);
        }
        float vnoise(vec2 p){
          vec2 i=floor(p),f=fract(p);f=f*f*(3.0-2.0*f);
          float a=fract(sin(dot(i,vec2(127.1,311.7)))*43758.5453);
          float b=fract(sin(dot(i+vec2(1.,0.),vec2(127.1,311.7)))*43758.5453);
          float c=fract(sin(dot(i+vec2(0.,1.),vec2(127.1,311.7)))*43758.5453);
          float d=fract(sin(dot(i+vec2(1.,1.),vec2(127.1,311.7)))*43758.5453);
          return mix(mix(a,b,f.x),mix(c,d,f.x),f.y);
        }
        // 2D Worley 细胞噪声(1 - minDist 形成蓬松鼓起的积云花椰菜边缘)
        float worley(vec2 p){
          vec2 n=floor(p),f=fract(p);
          float md=1.0;
          for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++){
            vec2 g=vec2(float(i),float(j));
            vec2 o=hash2(n+g);
            vec2 r=g+o-f;
            md=min(md,dot(r,r));
          }
          return 1.0-clamp(sqrt(md),0.0,1.0);
        }
        float fbm(vec2 p){
          float v=0.0,a=0.5;
          mat2 m=mat2(0.8,0.6,-0.6,0.8);
          for(int i=0;i<5;i++){v+=a*vnoise(p);p=m*p*2.04+vec2(2.3,1.7);a*=0.5;}
          return v;
        }
        float cloudShape(vec2 uv, float t){
          vec2 wind=vec2(t*0.008,t*0.0025);
          // 主视向(-Z)处 uv.y 约在 -1.8..-5.0，把斜掠云带精准落在篮筐正后上方蓝天中，同时左右留出清透钴蓝晴空
          vec2 diag=vec2(uv.x*0.34+uv.y*0.18, uv.y*0.72-uv.x*0.26);
          float band=exp(-pow((diag.y+2.35)*0.68,2.0))*1.05 + exp(-pow((diag.y+4.6)*0.75,2.0))*0.55;
          // Perlin-Worley 混合:Worley 做立体鼓包，高频 fbm 做云缘絮状拉丝侵蚀
          vec2 p=diag*0.95+wind;
          float w1=worley(p*1.10);
          float w2=worley(p*2.45-wind*1.4);
          float perlin=fbm(p*1.35+vec2(3.2,1.1));
          float erode=fbm(p*4.4-wind*2.2);
          float base=mix(perlin,w1*0.66+w2*0.34,0.58)*band;
          float c=smoothstep(0.28,0.62,base-erode*0.16);
          return c;
        }
        void main(){
          vec3 d=normalize(vDir);
          vec3 L=normalize(uSunDir);
          float h=clamp(d.y,0.0,1.0);
          // 真实相机直出感的加州低饱和灰钴蓝渐变 + 海岸 Marine Layer 奶灰蓝薄雾带(海天一体柔和过渡)
          vec3 zenith=vec3(0.10,0.36,0.66);
          vec3 midSky=vec3(0.22,0.55,0.82);
          vec3 lowSky=vec3(0.52,0.79,0.93);
          vec3 marineMist=vec3(0.73,0.80,0.85);
          vec3 sky=mix(marineMist,lowSky,smoothstep(0.0,0.085,h));
          sky=mix(sky,midSky,smoothstep(0.06,0.28,h));
          sky=mix(sky,zenith,smoothstep(0.24,0.76,h));

          // 克制柔和的逆光太阳大气微光(不炸白、不刺眼)
          float cosT=max(dot(d,L),0.0);
          sky+=vec3(0.86,0.92,0.96)*pow(cosT,12.0)*0.12;
          sky+=vec3(0.98,0.97,0.94)*pow(cosT,180.0)*0.22;

          // 极轻薄柔和高空丝缕卷云(保留干净开阔渐变蓝天，不再用大白团压住篮筐)
          if(d.y>0.04){
            vec2 uv=d.xz/(d.y+0.12)*1.35;
            vec2 wind=vec2(uTime*0.004,uTime*0.0015);
            vec2 diag=vec2(uv.x*0.30+uv.y*0.16, uv.y*0.65-uv.x*0.22);
            float w=fbm(diag*1.15+wind)*0.65+fbm(diag*2.6-wind*1.4)*0.35;
            float veil=smoothstep(0.54,0.82,w)*smoothstep(0.04,0.22,d.y)*smoothstep(0.85,0.35,d.y);
            vec3 veilCol=mix(vec3(0.82,0.88,0.93),vec3(0.96,0.97,0.98),0.6);
            sky=mix(sky,veilCol,veil*0.24);
          }
          gl_FragColor=vec4(sky,1.0);
        }`
    });
    const sky=new THREE.Mesh(skyGeo,skyMat);sky.name="medSky";sky.renderOrder=-100;sky.frustumCulled=false;
    s.root.add(sky);s.medSky=sky;s.medSkyShader=skyMat;

    /* ---- 2) 柔和丝绸感水平涌浪太平洋 Shader + 与天空同色 Marine Layer 无缝海天融合 ---- */
    const waterNormalTex=makeWaterNormalMap();
    const seaGeo=new THREE.PlaneGeometry(960,460,1,1);
    seaGeo.rotateX(-Math.PI/2);
    const seaMat=new THREE.ShaderMaterial({
      fog:false,
      uniforms:{uTime:{value:0},uSunDir:{value:sunDir.clone()},uNormalMap:{value:waterNormalTex}},
      vertexShader:`
        varying vec3 vWorld;
        void main(){
          vec4 wp=modelMatrix*vec4(position,1.0);
          vWorld=wp.xyz;
          gl_Position=projectionMatrix*viewMatrix*wp;
        }`,
      fragmentShader:`
        uniform float uTime;
        uniform vec3 uSunDir;
        uniform sampler2D uNormalMap;
        varying vec3 vWorld;
        void main(){
          vec3 V=normalize(cameraPosition-vWorld);
          vec3 L=normalize(uSunDir);
          float dist=length(vWorld.xz-cameraPosition.xz);

          // 横向拉长 4:1 的柔和水平长涌浪(贴近高崖俯瞰真实太平洋的丝绸质感，无高频碎噪点)
          vec2 uvLong=vec2(vWorld.x*0.0085,vWorld.z*0.036);
          vec3 n1=texture2D(uNormalMap,uvLong+vec2(uTime*0.005,-uTime*0.010)).rgb*2.0-1.0;
          vec3 n2=texture2D(uNormalMap,uvLong*1.85+vec2(-uTime*0.008,uTime*0.007)).rgb*2.0-1.0;
          float distFade=1.0-smoothstep(40.0,260.0,dist)*0.68;
          vec2 slope=(n1.xy*0.58+n2.xy*0.32)*0.11*distFade;
          vec3 N=normalize(vec3(slope.x, 1.0, slope.y));
          vec3 H=normalize(L+V);

          // 克制的低饱和太平洋灰蓝水色 + 水平长涌浪明暗带
          float swellBand=sin(vWorld.z*0.14+n1.x*2.4+uTime*0.45)*0.5+0.5;
          vec3 waterNear=vec3(0.22,0.42,0.59);
          vec3 waterFar=vec3(0.36,0.56,0.70);
          vec3 waterCol=mix(waterNear,waterFar,smoothstep(20.0,200.0,dist));
          waterCol*=mix(0.92,1.06,swellBand*distFade);

          // 柔和菲涅尔天光反射
          float NdotV=max(dot(N,V),0.001);
          float F=0.02+0.98*pow(1.0-NdotV,4.5);
          vec3 marineMist=vec3(0.73,0.80,0.85);
          vec3 reflSky=mix(marineMist,vec3(0.42,0.68,0.86),0.45);
          vec3 col=mix(waterCol,reflSky,clamp(F*0.58+0.08,0.0,0.72));

          // 极柔和克制的水平丝绸微光(绝不炸白刺眼)
          float NdotH=max(dot(N,H),0.0);
          float softSheen=pow(NdotH,32.0);
          float microGlint=pow(NdotH,180.0);
          vec2 toSea=normalize(vWorld.xz-cameraPosition.xz);
          float sunPath=smoothstep(0.86,0.996,dot(toSea,normalize(L.xz)));
          float rippleBreak=smoothstep(-0.10,0.18,n1.y+n2.y*0.5);
          col+=vec3(0.84,0.90,0.95)*softSheen*sunPath*(0.16+0.16*rippleBreak);
          col+=vec3(0.96,0.97,0.98)*microGlint*sunPath*(0.35+0.45*rippleBreak);

          // 远海与天空底部的 Marine Layer 海雾严格同色无缝融合(彻底消灭硬海天线!)
          float haze=smoothstep(85.0,330.0,dist);
          col=mix(col,marineMist,haze);
          gl_FragColor=vec4(col,1.0);
        }`
    });
    const sea=new THREE.Mesh(seaGeo,seaMat);
    sea.position.set(0,-4.4,CLIFF_Z-225);sea.name="medSea";
    s.root.add(sea);s.ocean=sea;s.medOceanShader=seaMat;

    /* ---- 3) 远海卡塔利娜岛保持极淡融入海雾，不做生硬切线 ---- */

    /* ---- 4) 摄影纹理起伏海崖草坡 + 1800 株风吹 3D 草叶(彻底告别纯色方块草地) ---- */
    b.box(0x6e7379,0,-.13,15,150,.12,62);
    const grassTex=new THREE.TextureLoader().load("assets/meadow/leafy-grass.jpg");
    grassTex.wrapS=grassTex.wrapT=THREE.RepeatWrapping;grassTex.repeat.set(22,5);
    grassTex.colorSpace=THREE.SRGBColorSpace;
    grassTex.anisotropy=Math.min(8,renderer.capabilities.getMaxAnisotropy());
    const bermGeo=new THREE.PlaneGeometry(176,30,72,16);
    bermGeo.rotateX(-Math.PI/2);
    const bp=bermGeo.attributes.position,bCol=new Float32Array(bp.count*3),tmpC=new THREE.Color();
    const bermHeight=(x,z)=>{
      // z=0 是靠近球场底线边缘(CLIFF_Z+1.6), z=-30 向海崖下方跌落
      const d=Math.max(0,-z);
      const slope=d<5.2?(Math.sin(d/5.2*Math.PI)*.26-d*.03):(-.15-(d-5.2)*.34);
      const hill=Math.sin(x*.065+1.1)*.28+Math.cos(x*.13)*.14;
      const leftRise=x<-18?Math.pow((-18-x)/36,1.6)*2.4:0;
      return slope+(d>1.2?hill*Math.min(1,(d-1.2)/4)+leftRise*Math.min(1,d/6):0);
    };
    for(let i=0;i<bp.count;i++){
      const x=bp.getX(i),lz=bp.getZ(i)-15; // lz in [-30, 0]
      const y=bermHeight(x,lz);
      bp.setXYZ(i,x,y,lz);
      // 深沉稳重的加州橄榄草绿(压低刺眼亮黄感，贴近实景草坪)
      const sunK=THREE.MathUtils.clamp(.48+y*.24+Math.sin(x*.23+lz*.31)*.06,.20,1.0);
      tmpC.setRGB(.24+.18*sunK,.35+.21*sunK,.12+.07*sunK);
      bCol[i*3]=tmpC.r;bCol[i*3+1]=tmpC.g;bCol[i*3+2]=tmpC.b;
    }
    bermGeo.setAttribute("color",new THREE.BufferAttribute(bCol,3));
    bermGeo.computeVertexNormals();
    const bermMat=new THREE.MeshStandardMaterial({
      map:grassTex,bumpMap:grassTex,bumpScale:.045,vertexColors:true,
      roughness:.92,metalness:0
    });
    const berm=new THREE.Mesh(bermGeo,bermMat);
    berm.position.set(0,.02,CLIFF_Z+1.6);
    berm.receiveShadow=true;berm.name="laGrassBerm";
    s.root.add(berm);

    // 1800 株低矮细密加州海崖草簇，自然融入摄影草坪纹理
    {
      const count=M?700:1800;
      const bladeGeo=new THREE.ConeGeometry(.024,.14,3);
      bladeGeo.translate(0,.07,0);
      const bladeMat=new THREE.MeshLambertMaterial({color:0x445e22});
      const blades=new THREE.InstancedMesh(bladeGeo,bladeMat,count);
      const dum=new THREE.Object3D(),cTmp=new THREE.Color();
      for(let i=0;i<count;i++){
        const gx=(R()-.5)*64;
        const gz=-.25-Math.pow(R(),1.35)*6.4;
        const gy=bermHeight(gx,gz)+.005;
        dum.position.set(gx,gy,CLIFF_Z+1.6+gz);
        dum.rotation.set((R()-.5)*.45,R()*6.283,(R()-.5)*.45);
        const sc=.75+R()*.85;
        dum.scale.set(sc,.65+R()*.75,sc);
        dum.updateMatrix();
        blades.setMatrixAt(i,dum.matrix);
        const tint=.78+R()*.26;
        cTmp.setRGB(.30*tint,.44*tint,.16*tint);
        blades.setColorAt(i,cTmp);
      }
      blades.instanceMatrix.needsUpdate=true;
      if(blades.instanceColor)blades.instanceColor.needsUpdate=true;
      blades.name="laGrassBlades";
      s.root.add(blades);
    }

    // 球场外围风化水泥路缘石
    b.box(0x8a8f95,0,.02,CLIFF_Z+1.75,38,.08,.28);

    /* ---- 5) 草坡上并肩看海的逆光剪影观众 + 崖边野黄花与灌木 ---- */
    const sitters=[[4.2,CLIFF_Z-.2],[5.4,CLIFF_Z-.3]];
    sitters.forEach(([sx,sz],idx)=>{
      const col=idx===0?0x181e25:0x1f262e;
      b.box(col,sx,.36,sz,.36,.48,.24);
      b.add("sphere",col,sx,.72,sz,.14,.15,.14);
      b.box(col,sx-.09,.16,sz-.24,.13,.16,.36);
      b.box(col,sx+.09,.16,sz-.24,.13,.16,.36);
    });
    // 崖沿克制低饱和海岸野草与微黄野花(避免刺眼亮黄圆球)
    for(let i=0;i<(M?10:20);i++){
      const fx=-22+R()*48,fz=CLIFF_Z-3.2-R()*3.2;
      const fy=bermHeight(fx,fz-(CLIFF_Z+1.6));
      b.add("blob",i%3===0?0x9c9232:(i%3===1?0x6e782c:0x3a5220),fx,fy+.12,fz,.28+R()*.36,.15+R()*.14,.26+R()*.32);
    }
    // 零星低矮海岸灌木丛
    for(const [bx,bz,bs] of [[-12.5,CLIFF_Z-1.4,.95],[8.8,CLIFF_Z-1.2,.82],[13.5,CLIFF_Z-1.8,1.05],[-22,CLIFF_Z-2.6,1.2]]){
      for(let k=0;k<4;k++){
        b.add("blob",k%2?0x3a5220:0x4b6629,bx+(R()-.5)*.6*bs,.26*bs+k*.07,bz+(R()-.5)*.5*bs,(.42+R()*.28)*bs,(.30+R()*.22)*bs,(.40+R()*.25)*bs);
      }
    }

    /* ---- 6) 保持篮筐后方海平面 100% 开阔无遮挡(不放挡海的树) ---- */

    /* ---- 7) 圣佩德罗真实周边环境:左右缓升半山草坡 + 韩国友谊钟亭 + 南加州海岸山坡民居 ---- */
    const hillMat=new THREE.MeshStandardMaterial({
      map:grassTex,bumpMap:grassTex,bumpScale:.04,vertexColors:true,roughness:.93,metalness:0
    });
    const buildHill=(cx,cz,w,d,peakX,peakH,name)=>{
      const hg=new THREE.PlaneGeometry(w,d,28,20);hg.rotateX(-Math.PI/2);
      const hp=hg.attributes.position,hc=new Float32Array(hp.count*3),c=new THREE.Color();
      for(let i=0;i<hp.count;i++){
        const lx=hp.getX(i),lz=hp.getZ(i);
        // 向外侧(peakX方向)平滑抬升为加州半山坡，靠球场一侧平滑落回 y=0
        const t=THREE.MathUtils.clamp((lx*Math.sign(peakX)+w*.42)/(w*.84),0,1);
        const ridge=Math.pow(t,1.55)*peakH*(.72+.28*Math.cos(lz/d*Math.PI));
        const undul=Math.sin((cx+lx)*.09)*Math.cos((cz+lz)*.08)*.55*t;
        const y=Math.max(-.12,ridge+undul);
        hp.setY(i,y);
        // 加州阳光草坡 + 干草金黄混色
        const k=THREE.MathUtils.clamp(.48+y/Math.max(peakH,1)*.42+Math.sin(lx*.2+lz*.2)*.07,.25,1);
        c.setRGB(.46+.28*k,.55+.26*k,.22+.12*k);
        hc[i*3]=c.r;hc[i*3+1]=c.g;hc[i*3+2]=c.b;
      }
      hg.setAttribute("color",new THREE.BufferAttribute(hc,3));
      hg.computeVertexNormals();
      const hm=new THREE.Mesh(hg,hillMat);hm.position.set(cx,0,cz);hm.receiveShadow=true;hm.name=name;
      s.root.add(hm);
    };
    // 左侧(-X)圣佩德罗草丘半山坡(承载韩国友谊钟亭)
    buildHill(-36,6,48,54,-1,6.8,"sanPedroLeftHill");
    // 右侧(+X)圣佩德罗半山坡(承载加州海岸山坡住宅群)
    buildHill(36,8,48,58,1,7.8,"sanPedroRightHill");
    // 后方(+Z)缓缓抬升的山坡与社区背景
    {
      const bg=new THREE.PlaneGeometry(140,42,36,12);bg.rotateX(-Math.PI/2);
      const bp2=bg.attributes.position,bc2=new Float32Array(bp2.count*3),c=new THREE.Color();
      for(let i=0;i<bp2.count;i++){
        const lx=bp2.getX(i),lz=bp2.getZ(i);
        const t=THREE.MathUtils.clamp((lz+21)/42,0,1);
        const y=Math.pow(t,1.5)*7.2+Math.sin(lx*.07)*.6*t;
        bp2.setY(i,y);
        c.setRGB(.48+.22*t,.56+.20*t,.24+.10*t);
        bc2[i*3]=c.r;bc2[i*3+1]=c.g;bc2[i*3+2]=c.b;
      }
      bg.setAttribute("color",new THREE.BufferAttribute(bc2,3));bg.computeVertexNormals();
      const bm=new THREE.Mesh(bg,hillMat);bm.position.set(0,0,42);bm.receiveShadow=true;bm.name="sanPedroBackHill";
      s.root.add(bm);
    }

    // 地标:天使之门「韩国友谊钟亭 (Korean Friendship Bell)」坐落在左侧草丘高点
    {
      const kx=-33,ky=4.2,kz=-8;
      // 八角石台基座
      b.box(0xd4cbb8,kx,ky+.45,kz,6.8,.9,6.8);
      b.box(0xc2b8a3,kx,ky+.98,kz,6.0,.24,6.0);
      // 12 根朱红亭柱
      for(let i=0;i<8;i++){
        const a=i*Math.PI/4;
        b.box(0x9a2c22,kx+Math.cos(a)*2.45,ky+2.65,kz+Math.sin(a)*2.45,.28,3.2,.28);
      }
      // 中央青铜友谊大钟
      b.add("sphere",0x4a5b4e,kx,ky+2.25,kz,.78,1.05,.78);
      // 传统双层飞檐黛青瓦顶
      b.box(0x2c4b47,kx,ky+4.45,kz,7.6,.48,7.6);
      b.box(0x233d3a,kx,ky+5.05,kz,5.4,.56,5.4);
      b.box(0x1d3330,kx,ky+5.65,kz,3.2,.52,3.2);
      b.box(0xc7a354,kx,ky+6.12,kz,.35,.55,.35); // 亭顶金刹
    }

    // 南加州圣佩德罗半山坡住宅群(沿 +X 山坡与 +Z 后坡错落分布，暖灰泥外墙 + 红陶瓦/深灰坡顶)
    const stucco=[0xe6ddd0,0xd9cebc,0xcad4dc,0xded5c5,0xebe4d8,0xd2c4b0];
    const roofs=[0xa65338,0x42474e,0x8f4933,0x52565c];
    const addHillHouse=(hx,hy,hz,w,h,d,rotY,idx)=>{
      const wallC=stucco[idx%stucco.length],roofC=roofs[idx%roofs.length];
      b.box(wallC,hx,hy+h*.5,hz,w,h,d,0,rotY,0);
      // 斜坡屋顶(三层收窄瓦顶)
      b.box(roofC,hx,hy+h+.22,hz,w+.35,.32,d+.35,0,rotY,0);
      b.box(roofC,hx,hy+h+.58,hz,w*.74,.38,d*.74,0,rotY,0);
      b.box(roofC,hx,hy+h+.92,hz,w*.44,.32,d*.44,0,rotY,0);
      // 朝向球场一侧的玻璃窗与白色窗框
      const faceSign=hx>0?-1:1;
      for(let wz=-d*.28;wz<=d*.28+.01;wz+=d*.28){
        b.box(0x2a3b4c,hx+faceSign*(w*.5+.03),hy+h*.62,hz+wz,.08,.85,1.05,0,rotY,0);
      }
      // 山坡挡土墙底座
      b.box(0x9a9488,hx,hy-.45,hz,w+.4,1.1,d+.4,0,rotY,0);
    };
    const rightHouses=[
      [25,1.8,-7,6.2,3.4,5.4,-.12],[29,3.2,2,6.8,3.6,6.0,-.08],[26,2.1,11,5.8,3.2,5.2,.05],
      [38,4.9,-4,7.2,3.8,6.2,-.1],[41,5.6,7,6.6,3.5,5.8,-.05],[35,4.2,17,6.4,3.4,5.5,.08],
      [48,6.8,-10,7.0,3.8,6.0,-.14],[49,7.1,14,6.8,3.6,5.8,.04]
    ];
    rightHouses.forEach((p,i)=>{if(!M||i<5)addHillHouse(p[0],p[1],p[2],p[3],p[4],p[5],p[6],i);});
    const backHouses=[
      [-26,3.6,33,6.6,3.5,5.6,.12],[-12,2.8,34,6.4,3.4,5.4,.04],[4,3.0,35,6.8,3.6,5.8,-.04],
      [18,3.5,33,6.4,3.5,5.5,-.1],[32,4.6,31,7.0,3.7,6.0,-.14]
    ];
    backHouses.forEach((p,i)=>{if(!M||i<3)addHillHouse(p[0],p[1],p[2],p[3],p[4],p[5],p[6],i+4);});

    // 公园草坡边的木质野餐桌椅(天使之门公园标配)
    for(const [tx,ty,tz] of [[-16.5,.45,-3.5],[17.2,.55,-2.5],[16.8,.45,6.5]]){
      b.box(0x7c5f46,tx,ty+.74,tz,1.8,.08,.9);
      b.box(0x5c4635,tx,ty+.37,tz-.32,1.5,.74,.1);
      b.box(0x5c4635,tx,ty+.37,tz+.32,1.5,.74,.1);
      b.box(0x7c5f46,tx,ty+.44,tz-.72,1.8,.07,.32);
      b.box(0x7c5f46,tx,ty+.44,tz+.72,1.8,.07,.32);
    }

    /* ---- 8) 两侧山坡加州棕榈与海岸松柏(树冠随海风微摆) ---- */
    const palmSpots=[[-22,-10,1.05],[-27,6,1.12],[-19,14,.95],[21,-9,1.02],[24,6,1.08],[19,16,.96],[32,-12,1.15]];
    palmSpots.forEach(([px,pz,sc],idx)=>{
      if(M&&idx%2===1)return;
      const baseH=Math.abs(px)>25?2.2:.8;
      const h=(5.4+R()*1.8)*sc;
      b.box(0x5c4d3e,px,baseH+h*.5,pz,.24*sc,h,.24*sc,(R()-.5)*.08,0,(R()-.5)*.08);
      const pv=new THREE.Group();pv.position.set(px,baseH+h,pz);s.root.add(pv);
      const lb=batch();
      for(let k=0;k<7;k++){
        const a=k*Math.PI*2/7;
        for(let seg=0;seg<3;seg++){
          lb.box(seg%2?0x466b32:0x365726,Math.cos(a)*(.45+seg*.62)*sc,.35-seg*seg*.12,Math.sin(a)*(.45+seg*.62)*sc,
            .50*sc,.09,1.02*sc,.12+seg*.18,a+Math.PI/2);
        }
      }
      lb.finish(pv,"laCoastPalm");
      s.plants.push({pivot:pv,phase:R()*6.28,amp:.032});
    });
  }
  function coast(s,b){
    // 1. Vice Beach (Ocean Drive) 热带棕榈海滩球场：篮筐后方低矮草坡悬崖，直面加勒比-太平洋晚霞海面
    b.box(0x4f7442,0,-.06,-13.2,120,.14,5.4);
    b.box(0x3a5a32,0,-.32,-16.2,120,.45,2.2);
    b.box(0xd9c7a3,0,-.95,-18.0,130,1.0,2.8); // 热带浅金色沙滩岩壁
    b.box(0x454c59,0,-.12,21,120,.1,24);

    // 远处岛屿薄暮剪影
    const islGeo=new THREE.BufferGeometry();
    const islPts=[[-72,0],[-58,1.8],[-44,4.2],[-32,4.9],[-20,3.8],[-8,2.6],[8,1.5],[24,.7],[38,0]];
    const iPos=[];
    for(let i=0;i<islPts.length-1;i++){
      const [x0,h0]=islPts[i],[x1,h1]=islPts[i+1];
      iPos.push(x0,-1.4,-118, x1,-1.4,-118, x0,h0-1.4,-118, x1,-1.4,-118, x1,h1-1.4,-118, x0,h0-1.4,-118);
    }
    islGeo.setAttribute("position",new THREE.Float32BufferAttribute(iPos,3));
    const islMesh=new THREE.Mesh(islGeo,new THREE.MeshBasicMaterial({color:0x5e4c72,side:THREE.DoubleSide,fog:false}));
    islMesh.name="catalinaIsland";s.root.add(islMesh);

    // 2. 真实动态海浪着色器：落日金波随比分渐变为 GTA 6 粉紫+青蓝霓虹海平线辉光
    const oceanGeo=new THREE.PlaneGeometry(260,135,84,48);oceanGeo.rotateX(-Math.PI/2);
    const oceanMat=new THREE.ShaderMaterial({
      uniforms:{
        uTime:{value:0},
        uProgress:{value:0},
        uSunPos:{value:new THREE.Vector3(-24,7.5,-92)}
      },
      vertexShader:`uniform float uTime;varying vec3 vWorld;varying float vCrest;
        void main(){
          vec3 p=position;
          float w1=sin(p.z*.28+uTime*1.4+p.x*.05)*.22;
          float w2=cos(p.x*.18-p.z*.19+uTime*1.05)*.14;
          float w3=sin(p.z*.65+uTime*2.1)*.07;
          p.y+=w1+w2+w3;
          vCrest=clamp((w1+w2+.2)/.55,0.,1.);
          vec4 wp=modelMatrix*vec4(p,1.);
          vWorld=wp.xyz;
          gl_Position=projectionMatrix*viewMatrix*wp;
        }`,
      fragmentShader:`uniform float uTime;uniform float uProgress;uniform vec3 uSunPos;
        varying vec3 vWorld;varying float vCrest;
        void main(){
          vec3 V=normalize(cameraPosition-vWorld);
          float gx=cos(vWorld.x*.18-vWorld.z*.19+uTime*1.05)*.18*.14+.05*cos(vWorld.z*.28+uTime*1.4+vWorld.x*.05)*.22;
          float gz=.28*cos(vWorld.z*.28+uTime*1.4+vWorld.x*.05)*.22-.19*cos(vWorld.x*.18-vWorld.z*.19+uTime*1.05)*.14+.65*cos(vWorld.z*.65+uTime*2.1)*.07;
          vec3 N=normalize(vec3(-gx,1.0,-gz));
          float fres=pow(1.0-max(dot(N,V),0.0),3.8);
          vec3 deepCol=mix(vec3(.04,.16,.28),vec3(.02,.05,.16),uProgress);
          vec3 skyRef=mix(vec3(.95,.42,.28),mix(vec3(.78,.18,.56),vec3(.08,.24,.44),smoothstep(.65,1.0,uProgress)),smoothstep(.25,.75,uProgress));
          vec3 col=mix(deepCol,skyRef,fres*.52);
          vec3 L=normalize(uSunPos-vWorld);
          vec3 H=normalize(L+V);
          float glint=pow(max(dot(N,H),0.0),68.0)*(1.0-uProgress*.85);
          col+=vec3(1.0,.76,.40)*glint*1.45;
          // 黄昏与夜晚开启海面粉紫/青蓝霓虹天光涟漪反射
          float neonMask=smoothstep(.45,.95,uProgress);
          float horBand=exp(-abs(vWorld.z+108.0)*.045)*neonMask;
          col+=mix(vec3(.96,.20,.62),vec3(.10,.92,1.0),.5+.5*sin(vWorld.x*.07+uTime*.9))*horBand*(.24+.30*fres);
          // 岸边拍岸白浪泡沫 + 波峰白沫
          float shore=smoothstep(-25.0,-18.0,vWorld.z);
          float surfBand=smoothstep(.52,.96,sin(vWorld.z*.85+uTime*1.75+sin(vWorld.x*.14)));
          float foam=clamp(shore*surfBand*.85+pow(vCrest,3.8)*.28,0.0,1.0);
          col=mix(col,mix(vec3(.96,.90,.86),vec3(.52,.64,.82),uProgress),foam*.75);
          gl_FragColor=vec4(col,1.0);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }`
    });
    const ocean=new THREE.Mesh(oceanGeo,oceanMat);
    ocean.position.set(0,-1.25,-84);ocean.name="pacificOcean";s.root.add(ocean);
    s.ocean=ocean;s.oceanShader=oceanMat;s.wave=null;

    // 3. 晚霞火烧云 (热粉与落日珊瑚金)
    const sunsetClouds=new THREE.Group();sunsetClouds.name="sunsetAfterglowClouds";
    const cloudSpecs=[
      [-28,15,-92,38,3.6,0xff6b6b,.52],[12,18,-96,46,4.2,0xf43f8e,.46],
      [-6,11.5,-88,34,2.8,0xffb45c,.56],[34,13.5,-90,30,3.0,0xe04888,.44],
      [-44,12,-85,28,2.6,0xff8e53,.42],[2,23,-98,54,4.8,0xb8489c,.36]
    ];
    cloudSpecs.forEach(([cx,cy,cz,cw,ch,col,op])=>{
      const cm=new THREE.ShaderMaterial({
        transparent:true,depthWrite:false,fog:false,
        uniforms:{uCol:{value:new THREE.Color(col)},uOp:{value:op}},
        vertexShader:`varying vec2 vUv;void main(){vUv=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}`,
        fragmentShader:`uniform vec3 uCol;uniform float uOp;varying vec2 vUv;
          void main(){
            vec2 p=vUv*2.-1.;float d=dot(vec2(p.x*.85,p.y*1.2),vec2(p.x*.85,p.y*1.2));
            float a=smoothstep(1.,.1,d)*(.6+.4*sin(vUv.x*14.+vUv.y*6.));
            gl_FragColor=vec4(uCol,a*uOp);
          }`
      });
      const m=new THREE.Mesh(new THREE.PlaneGeometry(cw,ch),cm);
      m.position.set(cx,cy,cz);sunsetClouds.add(m);
    });
    s.root.add(sunsetClouds);s.sunsetClouds=sunsetClouds;

    // 4. Ocean Drive 粉彩装饰艺术 (Art Deco) 海滨酒店排屋 (|x|>=20.9, z=-12,2,16, 留足菜单环绕净空并框住球场视野)
    const hotelColors=[0xf48fb1,0x5eead4,0xfde047,0xc4b5fd];
    const decoNeons=[batch(),batch()];
    const decoNeonHex=[0xff2e88,0x18f0ff];
    for(const side of [-1,1]){
      b.box(0x8c877c,side*21,-.08,4,5.6,.10,48); // Ocean Drive 海滨人行大道
      b.box(side<0?0x28bfd4:0xe03e7a,side*18.6,.03,4,.14,.14,48);
      for(let k=0;k<3;k++){
        const hz=-12+k*14,hx=side*24.5,w=7.2,d=10.5,h=11.0+(k%2)*3.8;
        const hCol=hotelColors[(k+(side>0?2:0))%4],faceX=hx-side*(w*.5+.04);
        b.box(hCol,hx,h/2,hz,w,h,d);
        b.box(0xffffff,hx,h+.24,hz,w+.4,.42,d+.4);
        b.box(0xf5eedc,faceX-side*.26,h*.55,hz,.42,h*.85,1.2); // 中央突出 Art Deco 鳍片
        // 阶梯状女儿墙冠顶 + 荧光门窗与垂直霓虹灯牌
        b.box(hCol,hx,h+.85,hz,w*.55,.9,4.2);
        decoNeons[(k+1)%2].box(0xffffff,faceX-side*.50,h*.56,hz,.14,h*.76,.34);
        decoNeons[k%2].box(0xffffff,faceX-side*.14,h+.30,hz,.18,.20,d+.25);
        for(let y=2.6;y<h-1.2;y+=2.8){
          b.box(0xf7f2e8,faceX-side*.20,y+1.0,hz,.38,.15,d+.15); // 迈阿密特征横向遮阳檐
          for(let dz=-3.4;dz<=3.4;dz+=2.2){
            b.box(0x203846,faceX,y,hz+dz,.06,1.3,1.2);
            decoNeons[(k+Math.round(y))%2].box(0xffffff,faceX-side*.05,y,hz+dz,.04,.95,.85);
          }
        }
      }
    }

    // 5. 海岸 Art Deco 粉青双色救生塔 (x=-16.8, z=-12.5, 高<4.3m, 安全避开所有相机)
    (()=>{
      const tx=-16.8,tz=-12.5;
      for(const dx of [-.95,.95])for(const dz of [-.95,.95])b.box(0xf5eedc,tx+dx,.72,tz+dz,.16,1.44,.16);
      b.box(0x5eead4,tx,1.45,tz,3.1,.16,3.1);
      b.box(0xf48fb1,tx,2.45,tz,2.35,1.8,2.35);
      b.box(0x234252,tx+1.19,2.6,tz,.06,.75,1.4); // 朝海/场大窗
      b.box(0xffffff,tx,3.45,tz,3.2,.18,3.2);
      b.box(0x28bfd4,tx,3.62,tz,1.4,.22,1.4);
      decoNeons[0].box(0xffffff,tx,3.50,tz,3.26,.11,3.26); // 救生塔霓虹檐灯
      b.box(0xfacc15,tx+1.65,.78,tz+.6,.12,1.65,.42,0,0,-.22); // 倚靠冲浪板
    })();

    decoNeons.forEach((nb,idx)=>{
      const m=nb.finish(s.root,`beachDecoNeon_${idx}`,true);
      if(!m)return;
      const c=new THREE.Color(decoNeonHex[idx]);
      m.material.color.copy(c).multiplyScalar(.12);
      s.lights.push({mesh:m,threshold:.22+idx*.24,baseColor:c});
    });

    // 6. 海面上冲浪的人 (保留并适配霓虹海岸浪)
    s.surfers=[];
    const surferConfigs=[
      [-20,-28,0xf2ede0,0x22262e,1.0,0.0],
      [-5,-34,0xf43f8e,0x1f2833,0.85,1.8],
      [14,-26,0x22d3ee,0x2b2420,1.15,3.4],
      [28,-38,0xfacc15,0x202830,0.9,5.0]
    ];
    surferConfigs.forEach(([sx,sz,boardCol,suitCol,spd,ph])=>{
      const sg=new THREE.Group(),sb=batch();
      sb.box(boardCol,0,0,0,.52,.06,1.85);
      sb.box(suitCol,0,.38,.05,.24,.52,.18,.15,0,0);
      sb.add("sphere",0xdfb48c,0,.78,.12,.11,.12,.11);
      sb.box(suitCol,-.26,.5,.05,.38,.09,.09,0,0,-.35);
      sb.box(suitCol,.26,.5,.05,.38,.09,.09,0,0,.35);
      sb.box(suitCol,-.11,.15,-.12,.11,.34,.12,-.35,0,0);
      sb.box(suitCol,.11,.15,.22,.11,.34,.12,.35,0,0);
      sb.finish(sg,"surferMesh");
      sg.position.set(sx,-1.05,sz);sg.rotation.y=.35;s.root.add(sg);
      s.surfers.push({g:sg,baseX:sx,baseZ:sz,speed:spd,phase:ph});
    });

    // 7. 彩蛋 ①：海岸崖边涉水与晚霞高空V字编队的粉色火烈鸟群 (Pink Flamingos)
    s.flamingos=[];
    const makeFlamingo=(flying)=>{
      const fg=new THREE.Group(),fb=batch();
      fb.add("sphere",0xff4d88,0,0,0,.15,.13,.26); // 粉红躯干
      fb.box(0xff7aa8,0,.04,-.06,.24,.10,.20);
      if(!flying){
        fb.box(0xe8997a,-.05,-.28,0,.032,.46,.032);
        fb.box(0xe8997a,.05,-.24,.02,.032,.36,.032);
      }else{
        fb.box(0xff4d88,0,0,-.30,.04,.04,.34); // 飞行向后伸腿
      }
      fb.finish(fg,"flamingoBody");
      const neckPivot=new THREE.Group();neckPivot.position.set(0,.05,.16);
      const nb=batch();
      nb.box(0xff5c94,0,.14,.04,.05,.32,.05,flying?1.35:0,0,0);
      nb.add("sphere",0xff75a8,0,.30,flying?.22:.06,.055,.055,.065);
      nb.box(0x23262e,0,.28,flying?.28:.12,.035,.045,.09,.3,0,0); // 黑尖弯喙
      nb.finish(neckPivot,"flamingoHead");fg.add(neckPivot);
      const wingL=new THREE.Group(),wingR=new THREE.Group();
      wingL.position.set(-.13,.04,0);wingR.position.set(.13,.04,0);
      const wlb=batch();wlb.box(0xff2e78,-.20,0,0,.38,.035,.17);wlb.finish(wingL,"flamingoWingL");
      const wrb=batch();wrb.box(0xff2e78,.20,0,0,.38,.035,.17);wrb.finish(wingR,"flamingoWingR");
      if(!flying){wingL.rotation.z=.45;wingR.rotation.z=-.45;}
      fg.add(wingL);fg.add(wingR);
      return {g:fg,neckPivot,wingL,wingR};
    };
    // 5 只岸边粉红火烈鸟 (z=-15.2, 高度 <1.3m, 全在崖边两侧)
    [[-14.2,.5],[-12.4,.2],[-11.0,-.4],[11.2,.4],[13.6,-.2]].forEach(([fx,ry],idx)=>{
      const f=makeFlamingo(false);
      f.g.position.set(fx,.52,-15.2);f.g.rotation.y=ry;s.root.add(f.g);
      s.flamingos.push({...f,mode:"wade",baseX:fx,baseY:.52,baseZ:-15.2,baseRy:ry,phase:idx*1.25});
    });
    // 5 只夕阳海天一线飞过的 V 字形火烈鸟群 (y=13.5, z=-56)
    for(let idx=0;idx<5;idx++){
      const f=makeFlamingo(true);
      const bx=-38-Math.abs(idx-2)*2.6,by=13.5+(idx%2)*.45,bz=-56+(idx-2)*2.4;
      f.g.position.set(bx,by,bz);f.g.rotation.y=Math.PI/2;s.root.add(f.g);
      s.flamingos.push({...f,mode:"fly",baseX:bx,baseY:by,baseZ:bz,speed:5.2,phase:idx*.75});
    }

    // 8. 彩蛋 ②：近海疾驰的 Vice 离岸快艇 + V字浪花尾迹 (z=-46 与 z=-60)
    s.speedboats=[];
    [[-34,-46,1,0xffffff,0xff2e88],[38,-60,-1,0xf0f6fa,0x18f0ff]].forEach(([bx,bz,dir,hullCol,trimCol],idx)=>{
      const bg=new THREE.Group(),bb=batch();
      bb.box(hullCol,0,.15,0,4.8,.55,1.5);
      bb.box(hullCol,dir*2.7,.22,0,1.2,.38,1.0); // 尖锐船首
      bb.box(trimCol,0,.30,0,4.6,.12,1.56);     // 霓虹涂装条纹
      bb.box(0x1f3646,dir*.2,.58,0,1.6,.35,1.15); // 倾斜挡风玻璃
      bb.box(0x28303c,-dir*2.45,.28,0,.35,.5,.4); // 外挂双引擎
      bb.finish(bg,"viceSpeedboat");
      const wakeMat=new THREE.MeshBasicMaterial({color:0xecfaff,transparent:true,opacity:.58,depthWrite:false,side:THREE.DoubleSide});
      const wake=new THREE.Mesh(new THREE.PlaneGeometry(8.5,2.4),wakeMat);
      wake.rotation.x=-Math.PI/2;wake.position.set(-dir*6.4,.04,0);bg.add(wake);
      bg.position.set(bx,-1.18,bz);s.root.add(bg);
      s.speedboats.push({g:bg,wakeMat,dir,baseZ:bz,speed:7.5+idx*1.6,phase:idx*2.1});
    });

    // 9. 彩蛋 ③：远空巡航 Vice City 霓虹广告飞艇 (y=25, z=-92)
    (()=>{
      const blG=new THREE.Group(),blb=batch();
      blb.add("sphere",0xe8eef5,0,0,0,8.2,2.5,2.6);
      blb.box(0x202a38,0,-2.6,0,4.2,.8,1.1); // 吊舱
      blb.box(0xff2e88,-6.2,1.6,0,2.4,1.6,.22); // 尾翼
      blb.box(0x18f0ff,-6.2,-1.4,0,2.4,1.4,.22);
      blb.box(0x18f0ff,-6.2,0,1.8,2.4,.22,1.6);
      blb.box(0x18f0ff,-6.2,0,-1.8,2.4,.22,1.6);
      blb.finish(blG,"viceBlimp");
      const neonB=batch();
      neonB.box(0xffffff,0,0,2.58,8.5,.45,.12);neonB.box(0xffffff,0,0,-2.58,8.5,.45,.12);
      const neonBMesh=neonB.finish(blG,"viceBlimpNeon",true);
      const bc=new THREE.Color(0xff2e88);neonBMesh.material.color.copy(bc).multiplyScalar(.16);
      s.lights.push({mesh:neonBMesh,threshold:.32,baseColor:bc});
      blG.position.set(-28,25,-92);s.root.add(blG);
      s.blimp={g:blG,speed:2.4};
    })();

    // 远侧椰林与 Ocean Drive 霓虹路灯 (沿海岸线与人行大道外侧，避开酒店实体与环绕轨道)
    for(const [tx,tz,sc] of [[-19,-14,1.02],[18,-15,.95],[-19.5,6,1.05],[19.5,12,1.0]]){
      tree(s,b,tx,tz,"palm",sc);
    }
    for(const [lx,lz] of [[-13,-6],[13,-6],[-13,12],[13,12]]){
      lamp(s,b,lx,lz,5,lx<0?0x18f0ff:0xff2e88,lx<0?1:-1);
    }

    const sunDisc=new THREE.Mesh(new THREE.SphereGeometry(3.2,20,14),new THREE.MeshBasicMaterial({color:0xffb85c,transparent:true,fog:false}));
    sunDisc.position.set(-24,7.5,-96);s.root.add(sunDisc);s.sunDisc=sunDisc;
    s.nightColors=[0xf47b42,0xd9387c,0x3b2667,0x091328].map(c=>new THREE.Color(c));
    s.skyColor=new THREE.Color();s.fogTint=new THREE.Color(0x4b2b58);s.oceanDay=new THREE.Color(0x163754);s.oceanNight=new THREE.Color(0x0a1628);
    s.cloudDayTint=new THREE.Color(0xffb89e);s.cloudNightTint=new THREE.Color(0x3b2d66);s.tmpCloudTint=new THREE.Color();
    s.sky=s.root.getObjectByName("aibaSkyDome");if(s.sky){s.skyBase=s.sky.geometry.attributes.color.array.slice();s.skyVertex=new THREE.Color();}
    const lMag=new THREE.PointLight(0xff4e98,0,26,1.3);lMag.position.set(-12,4.8,-2);s.root.add(lMag);s.realLights.push(lMag);
    const lCyn=new THREE.PointLight(0x28e8ff,0,26,1.3);lCyn.position.set(12,4.8,4);s.root.add(lCyn);s.realLights.push(lCyn);
  }
  function makeBirdPool(s){
    // Pool before gameplay starts: no UUID allocation / Math.random in flight updates.
    const coast=s.name==="beachSunset";
    s.birdPool=[];
    for(let i=0;i<3;i++){
      const g=new THREE.Group(),body=batch();body.add("sphere",s.name==="beachSunset"?0xdedbcb:0x565650,0,0,0,.09,.08,.27);body.finish(g,"birdBody");const wings=[];
      for(let side of [-1,1]){const w=new THREE.Group(),b=batch();b.box(s.name==="beachSunset"?0xd5d4c7:0x4b514e,side*.23,0,0,.48,.045,.18,0,side*.3);b.finish(w,"birdWing");g.add(w);wings.push(w);}
      g.visible=false;s.root.add(g);s.birdPool.push({g,wings,body:g.children[0],dir:new THREE.Vector3(),age:0,speed:0,phase:0});
    }
    if(coast){
      s.nextBird=5.5;
      loadVenueWildlife(s,"gull","coastGull",s.birdPool,(bird,model,mixer,actions)=>{
        bird.g.add(model);
        bird.body.visible=false;
        bird.wings.forEach(wing=>{wing.visible=false;});
        bird.flight={mixer,actions,active:null};
      });
    }
  }
  function birds(s,dt){
    if(!s.birdPool)return;
    s.nextBird-=dt;if(s.nextBird<=0&&s.birds.length===0){
      const coast=s.name==="beachSunset";
      s.nextBird=coast?17+s.r()*12:22+s.r()*26;
      const a=s.r()*Math.PI*2,count=1+Math.floor(s.r()*3);
      const shoreDirection=Math.cos(a)>0?1:-1;
      for(let i=0;i<count;i++){
        const b=s.birdPool[i],g=b.g;
        b.dir.set(coast?shoreDirection:Math.cos(a),0,coast?(s.r()-.5)*.16:Math.sin(a));
        b.age=0;b.speed=(coast?4.4:3.5)+s.r()*1.2;b.phase=s.r()*6.28;
        g.position.set(coast?-shoreDirection*(29+i*1.7):-b.dir.x*52+i,
          coast?5+i*.61+s.r()*1.8:8+s.r()*11,coast?-28-i*2+s.r()*3:-b.dir.z*52+COURT.midZ+i*1.2);
        g.rotation.set(0,Math.atan2(b.dir.x,b.dir.z),0,"YXZ");
        if(b.flight){b.flight.mixer.stopAllAction();b.flight.active=null;}
        g.visible=true;s.birds.push(b);
      }
    }
    for(let i=s.birds.length-1;i>=0;i--){
      const bird=s.birds[i],g=bird.g;
      bird.age+=dt;g.position.addScaledVector(bird.dir,dt*bird.speed);
      if(bird.flight){
        const {mixer,actions,active}=bird.flight;
        const next=(bird.age+bird.phase*.55)%6.1<1.65?actions.Fly:actions.Glide;
        if(active!==next){
          next.reset().play();
          if(active)active.crossFadeTo(next,.42,false);
          bird.flight.active=next;
        }
        g.rotation.z=Math.sin(bird.age*.75+bird.phase)*.13;
        mixer.update(dt);
      }else bird.wings.forEach((wing,j)=>{wing.rotation.z=(j?1:-1)*(.1+Math.sin(bird.age*7+bird.phase)*.35);});
      if(bird.age>(s.name==="beachSunset"?15:31)){g.visible=false;s.birds.splice(i,1);}
    }
  }
  const _vfxDummy=new THREE.Object3D(),_vfxColor=new THREE.Color();
  function buildViceAtmosphere(s){
    if(s.name!=="outdoorSunny"&&s.name!=="beachSunset")return;
    const rr=s.fxRng=rng(991023+(s.name==="beachSunset"?17:0));
    const vice=s.name==="outdoorSunny";
    // 1. 悬空萤光微尘：65% 环绕近端篮筐区域，35% 飘浮在球场外围，响应篮球尾迹与砸筐震荡
    const count=s.mobile?160:360;
    const pos=new Float32Array(count*3),col=new Float32Array(count*3);
    const home=new Float32Array(count*3),off=new Float32Array(count*3),vel=new Float32Array(count*3);
    const phase=new Float32Array(count),speed=new Float32Array(count);
    const pal=vice?[0xff1e80,0x00e5ff,0xffbe2e]:[0xffbe2e,0xff1e80,0x00e5ff];
    const pCols=pal.map(hex=>new THREE.Color(hex));
    for(let i=0;i<count;i++){
      const hoopZone=i<Math.floor(count*.65);
      const hx=hoopZone?(rr()-.5)*11:(rr()-.5)*19;
      const hy=hoopZone?(0.8+rr()*4.2):(0.6+rr()*3.6);
      const hz=hoopZone?(-11.5+rr()*7.0):(-12+rr()*32);
      home[i*3]=hx;home[i*3+1]=hy;home[i*3+2]=hz;
      pos[i*3]=hx;pos[i*3+1]=hy;pos[i*3+2]=hz;
      const c=pCols[i%pCols.length];
      col[i*3]=c.r;col[i*3+1]=c.g;col[i*3+2]=c.b;
      phase[i]=rr()*6.283;speed[i]=.6+rr()*1.1;
    }
    const geo=new THREE.BufferGeometry();
    geo.setAttribute("position",new THREE.BufferAttribute(pos,3));
    geo.setAttribute("color",new THREE.BufferAttribute(col,3));
    const cv=document.createElement("canvas");cv.width=cv.height=32;
    const cg=cv.getContext("2d"),rad=cg.createRadialGradient(16,16,1,16,16,16);
    rad.addColorStop(0,"rgba(255,255,255,1)");rad.addColorStop(.4,"rgba(255,255,255,.65)");rad.addColorStop(1,"rgba(255,255,255,0)");
    cg.fillStyle=rad;cg.fillRect(0,0,32,32);
    const spTex=new THREE.CanvasTexture(cv);
    const moteMat=new THREE.PointsMaterial({map:spTex,size:vice?.085:.08,vertexColors:true,transparent:true,opacity:.08,depthWrite:false,blending:THREE.AdditiveBlending});
    const motes=new THREE.Points(geo,moteMat);
    motes.name="viceFloatingMotes";motes.frustumCulled=false;motes.renderOrder=4;
    s.root.add(motes);

    // 2. 砸框与进球爆散 3D 彩纸/热带扶桑花瓣池 (36 片)
    const burstMax=36;
    const pGeo=new THREE.PlaneGeometry(.22,.13,2,1);
    const pp=pGeo.attributes.position;
    for(let i=0;i<pp.count;i++){
      const px=pp.getX(i);pp.setZ(i,px*px*1.8);
    }
    pGeo.computeVertexNormals();
    const bMat=new THREE.MeshBasicMaterial({color:0xffffff,transparent:true,opacity:.95,side:THREE.DoubleSide,depthWrite:false});
    const burstMesh=new THREE.InstancedMesh(pGeo,bMat,burstMax);
    burstMesh.name="viceHoopBurst";burstMesh.frustumCulled=false;
    burstMesh.instanceMatrix.setUsage(THREE.DynamicDrawUsage);
    const bPal=vice?[0xff2e88,0x18f0ff,0xffd23f,0xc058ff]:[0xff3e88,0xff8b3d,0x18f0ff,0xffe596];
    const slots=[];
    for(let i=0;i<burstMax;i++){
      const cHex=bPal[i%bPal.length];
      burstMesh.setColorAt(i,_vfxColor.setHex(cHex).convertSRGBToLinear());
      _vfxDummy.position.set(0,-99,0);_vfxDummy.scale.setScalar(.001);_vfxDummy.updateMatrix();
      burstMesh.setMatrixAt(i,_vfxDummy.matrix);
      slots.push({active:false,colorHex:cHex,x:0,y:0,z:0,vx:0,vy:0,vz:0,rx:0,ry:0,rz:0,vrx:0,vry:0,vrz:0,life:0,maxLife:1,scale:1});
    }
    if(burstMesh.instanceColor)burstMesh.instanceColor.needsUpdate=true;
    burstMesh.count=0;
    s.root.add(burstMesh);
    s.viceFx={motes,moteMat,count,home,off,vel,phase,speed,burstMesh,burstMax,slots,cursor:0};
  }
  function updateViceAtmosphere(s,dt,progress){
    const fx=s.viceFx;if(!fx)return;
    const t=s.time,pos=fx.motes.geometry.attributes.position.array;
    fx.moteMat.opacity=.08+clamp01(progress)*.52;
    const hasBalls=typeof balls!=="undefined"&&Array.isArray(balls);
    const damp=dt>0?Math.exp(-3.1*dt):1;
    for(let i=0;i<fx.count;i++){
      const j=i*3;
      const hx=fx.home[j]+Math.sin(t*fx.speed[i]+fx.phase[i])*.16;
      const hy=fx.home[j+1]+Math.cos(t*fx.speed[i]*.82+fx.phase[i])*.13;
      const hz=fx.home[j+2]+Math.sin(t*fx.speed[i]*.71+fx.phase[i]*1.3)*.16;
      let ox=fx.off[j],oy=fx.off[j+1],oz=fx.off[j+2];
      let vx=fx.vel[j],vy=fx.vel[j+1],vz=fx.vel[j+2];
      const px=hx+ox,py=hy+oy,pz=hz+oz;
      if(hasBalls&&dt>0){
        for(let bi=0;bi<balls.length;bi++){
          const b=balls[bi];if(!b||!b.mesh||!b.mesh.visible)continue;
          const bp=b.mesh.position,dx=px-bp.x,dy=py-bp.y,dz=pz-bp.z,d2=dx*dx+dy*dy+dz*dz;
          if(d2<6.76&&d2>.0001){
            const d=Math.sqrt(d2),inv=1/d,fall=(1-d/2.6)*dt*6.5;
            vx+=(dx*inv*2.4-dz*inv*1.6)*fall;
            vy+=(dy*inv*1.8+1.1)*fall;
            vz+=(dz*inv*2.4+dx*inv*1.6)*fall;
          }
        }
      }
      if(dt>0){
        vx=(vx-ox*3.6*dt)*damp;vy=(vy-oy*3.6*dt)*damp;vz=(vz-oz*3.6*dt)*damp;
        ox+=vx*dt;oy+=vy*dt;oz+=vz*dt;
        fx.off[j]=ox;fx.off[j+1]=oy;fx.off[j+2]=oz;
        fx.vel[j]=vx;fx.vel[j+1]=vy;fx.vel[j+2]=vz;
      }
      pos[j]=hx+ox;pos[j+1]=hy+oy;pos[j+2]=hz+oz;
    }
    fx.motes.geometry.attributes.position.needsUpdate=true;

    // 更新爆散的 3D 霓虹彩纸/扶桑花瓣
    let activeCount=0;
    const bDrag=dt>0?Math.exp(-2.1*dt):1;
    for(let i=0;i<fx.burstMax;i++){
      const p=fx.slots[i];if(!p.active)continue;
      if(dt>0){
        p.life+=dt;
        if(p.life>=p.maxLife){p.active=false;continue;}
        p.vy=(p.vy-2.2*dt)*bDrag;p.vx=p.vx*bDrag+.28*Math.sin(t*2.4+i)*dt;p.vz=p.vz*bDrag+.18*Math.cos(t*1.9+i)*dt;
        p.x+=p.vx*dt;p.y+=p.vy*dt;p.z+=p.vz*dt;
        if(p.y<.04){p.y=.04;p.vy*=-.25;p.vx*=.6;p.vz*=.6;}
        p.rx+=p.vrx*dt;p.ry+=p.vry*dt;p.rz+=p.vrz*dt;
      }
      const k=1-clamp01((p.life/p.maxLife-.72)/.28);
      _vfxDummy.position.set(p.x,p.y,p.z);
      _vfxDummy.rotation.set(p.rx+Math.sin(t*5+i)*.4,p.ry,p.rz);
      _vfxDummy.scale.setScalar(p.scale*k);
      _vfxDummy.updateMatrix();
      fx.burstMesh.setMatrixAt(activeCount,_vfxDummy.matrix);
      fx.burstMesh.setColorAt(activeCount,_vfxColor.setHex(p.colorHex).convertSRGBToLinear());
      activeCount++;
    }
    fx.burstMesh.count=activeCount;
    if(activeCount>0){
      fx.burstMesh.instanceMatrix.needsUpdate=true;
      if(fx.burstMesh.instanceColor)fx.burstMesh.instanceColor.needsUpdate=true;
    }
  }
  function hoopImpact(kind,x,y,z,force=3.0){
    const s=typeof environmentRoot!=="undefined"&&environmentRoot?.userData?.placeState;
    if(!s||!s.viceFx)return;
    const fx=s.viceFx,rr=s.fxRng;
    const amp=Math.min(5.0,Math.max(1.8,force||3.0));
    s.celebrateTimer=Math.max(s.celebrateTimer||0,kind==="made"?2.8:1.4);
    // 1. 冲击波弹开篮筐周围悬浮微尘
    for(let i=0;i<fx.count;i++){
      const j=i*3,px=fx.home[j]+fx.off[j],py=fx.home[j+1]+fx.off[j+1],pz=fx.home[j+2]+fx.off[j+2];
      const dx=px-x,dy=py-y,dz=pz-z,d2=dx*dx+dy*dy+dz*dz;
      if(d2<20.25&&d2>.0001){
        const d=Math.sqrt(d2),inv=1/d,fall=(1-d/4.5)*amp*1.5;
        fx.vel[j]+=(dx*inv-dz*inv*.45)*fall;
        fx.vel[j+1]+=(dy*inv+.35)*fall;
        fx.vel[j+2]+=(dz*inv+dx*inv*.45)*fall;
      }
    }
    // 2. 爆散 24..36 片 3D 热带花瓣 / 霓虹彩纸
    const burstCount=kind==="made"?36:(amp>3.1?28:24);
    for(let k=0;k<burstCount;k++){
      const slot=fx.slots[fx.cursor];fx.cursor=(fx.cursor+1)%fx.burstMax;
      const a=rr()*6.283,spd=(1.2+rr()*2.4)*(amp/3.0);
      slot.active=true;slot.x=x+(rr()-.5)*.45;slot.y=y+(rr()-.5)*.28;slot.z=z+(rr()-.5)*.45;
      slot.vx=Math.cos(a)*spd;slot.vy=1.4+rr()*2.6;slot.vz=Math.sin(a)*spd;
      slot.rx=rr()*6.28;slot.ry=rr()*6.28;slot.rz=rr()*6.28;
      slot.vrx=(rr()-.5)*8;slot.vry=(rr()-.5)*8;slot.vrz=(rr()-.5)*6;
      slot.life=0;slot.maxLife=1.4+rr()*1.3;slot.scale=.85+rr()*.6;
    }
  }
  function build(root,name){
    const s={root,name,r:rng(72191+Object.keys(palettes).indexOf(name)*173),time:0,mobile:matchMedia("(pointer:coarse)").matches,plants:[],clouds:[],vehicles:[],lights:[],realLights:[],birds:[],nextBird:24};root.userData.placeState=s;
    /* Keep the meadow horizon in the menu's wider orbit. */
    if(name==="flowerCourt")s.menuOrbit=[18,22,7.5,2.5];
    /* 湘南:校舍在 SCH_X=20、宽 13,占住 x 13.5~26.5,默认椭圆的 x=18 直接在楼里面;
       校舍拉远会掉进雾里(作者原注)。改成从校园树冠之上、外走廊之外绕过去:
       x 11.4 卡在校园树(冠顶约 7.3m)与外走廊楼板(x≥12.25)之间,机位抬到 10.4m
       从树冠上方掠过;椭圆拉长到 20,让长轴两端的俯角回到正常。 */
    if(name==="shonanCoast")s.menuOrbit=[11.4,20,10.4,2.6];
    const b=batch(),builder=({outdoorSunny:city,rainyCourt:rainTown,shonanCoast:shonan,medCliff:med,beachSunset:coast})[name];
    if(name==="walkingCastle")AIBAWalkingCastle.build(s,batch,hoopSupports(),surface(name));
    else if(name==="rainforest")AIBARainforest.build(s,batch);
    else if(name==="christmasEve")AIBAChristmasCourt.build(s,hoopSupports());
    else if(builder)builder(s,b);
    else AIBAWorldWonders.build(s,b,{batch,tree,facing,lunarMarkings});
    if(name!=="walkingCastle"&&!s.christmas)AIBAWorldLife.build(s,b,{batch,rng});
    if(name==="walkingCastle"){
      setPlaceHoops(true,true);
    }else if(name==="flowerCourt"){
      s.meadow.court=AIBAMeadowCourt.build(s,hoopSupports(),batch);
      setPlaceHoops(true,true);
    }else if(name==="lunarCrater"){
      buildLunarAerospaceHoops(s,root);
    }else if(name==="medCliff"){
      buildAngelsGateHoops(s,root);
    }else if(name==="rainforest"||s.christmas){
      setPlaceHoops(true,true);
    }else{
      themeHoops(s);
    }
    const architecture=b.finish(root,`placeArchitecture:${name}`);
    if(name==="rainforest"&&architecture)architecture.castShadow=true;
    if(name!=="lunarCrater"&&name!=="tokyoRooftop"&&name!=="flowerCourt"&&name!=="rainforest"&&name!=="medCliff"&&name!=="walkingCastle"&&!s.christmas){clouds(s);}
    if(name!=="lunarCrater"&&name!=="tokyoRooftop"&&name!=="rainforest"&&!s.christmas){makeBirdPool(s);}
    if(name==="outdoorSunny"){scene.fog.near=52;scene.fog.far=145;}
    if(name==="shonanCoast"){scene.fog.near=58;scene.fog.far=190;}
    if(name==="medCliff"){scene.fog.near=135;scene.fog.far=440;}
    if(name==="lunarCrater"){scene.fog.near=160;scene.fog.far=380;}
    if(name==="tokyoRooftop"){scene.fog.near=210;scene.fog.far=820;}
    if(name!=="lunarCrater"&&name!=="flowerCourt"&&name!=="rainforest"&&name!=="walkingCastle"&&!s.christmas){
      const tex=surface(name),m=courtFloor.material;courtFloor.userData.placeTexture=tex;m.map=tex;m.color.setHex(0xffffff);
      if(name==="medCliff"){
        const pbr=makeConcretePBRMaps();
        m.normalMap=pbr.normalMap;m.normalScale=new THREE.Vector2(.15,.15);
        m.roughnessMap=pbr.roughnessMap;m.roughness=1.0;
        m.clearcoat=0;m.envMapIntensity=.22;
      }else{
        m.normalMap=null;m.roughnessMap=null;
        /* Rain has a water film; forest soil stays rough, with only a faint damp sheen. */
        m.roughness=name==="rainyCourt"?.62:(name==="tokyoRooftop"?.46:(name==="shonanCoast"?.92:.95));
        m.clearcoat=name==="rainyCourt"?.12:(name==="tokyoRooftop"?.22:0);
        if(m.clearcoatRoughness!==undefined)m.clearcoatRoughness=(name==="rainyCourt"||name==="tokyoRooftop")?.24:.5;
        m.envMapIntensity=name==="tokyoRooftop"?.18:.04;
      }
      m.needsUpdate=true;
    }
    if(name==="outdoorSunny"||name==="beachSunset")buildViceAtmosphere(s);
    const hidden=["courtZone","courtLine","courtMark","nearCourtCrowdRoot"];
    if(name==="lunarCrater"||name==="flowerCourt"||name==="rainforest"||name==="walkingCastle"||s.christmas)hidden.push("courtFloor");
    scene.traverse(o=>{if(hidden.includes(o.name)){o.userData.placeHidden=o.visible;o.visible=false;}});
    if(s.christmas)AIBAChristmasCourt.update(s,0);
    document.documentElement.dataset.worldPlace=name;return s;
  }
  function update(dt,progress){
    const s=environmentRoot.userData.placeState;if(!s)return;s.time+=dt;
    if(s.castle){AIBAWalkingCastle.update(s);birds(s,dt);return;}
    if(s.christmas){AIBAChristmasCourt.update(s,dt);return;}
    AIBAWorldWonders.update(s,dt,progress);
    if(s.rainforest)AIBARainforest.update(s,dt,progress);
    s.plants.forEach(p=>{const t=s.time,phase=p.phase;p.pivot.rotation.z=(Math.sin(t*.8+phase)+.32*Math.sin(t*1.73+phase*2))*p.amp;p.pivot.rotation.x=Math.sin(t*.61+phase)*p.amp*.55;});
    if(s.meadowWind)s.meadowWind.value=s.time;
    if(s.medSkyShader)s.medSkyShader.uniforms.uTime.value=s.time;
    if(s.medSky&&typeof camera!=="undefined"&&camera)s.medSky.position.copy(camera.position);
    if(s.medOceanShader)s.medOceanShader.uniforms.uTime.value=s.time;
    /* 湘南的浪:整片泡沫缓慢向岸推移,循环 —— 和 beachSunset 的 s.wave 同机制,
       但那边由日落进度驱动,这里只跟时间。 */
    if(s.name==="shonanCoast"&&s.wave)s.wave.position.z=(s.time*.5)%11;
    /* 电车:t<0 是站外等待(不可见),t>=0 开始通过;跑完换下一个预生成的间隔。 */
    if(s.train){
      const tr=s.train;tr.t+=dt;
      if(tr.t<0){if(tr.g.visible)tr.g.visible=false;}
      else{
        // 湘南改版后电车沿 x 横穿画框(axis:"x"),旧的沿 z 走法保留给以后的场地。
        const p=tr.from-tr.t*tr.speed;
        if(p<tr.to){tr.g.visible=false;tr.t=-tr.gaps[tr.gi++%tr.gaps.length];}
        else{tr.g.visible=true;if(tr.axis==="x")tr.g.position.x=p;else tr.g.position.z=p;}
      }
    }
    s.clouds.forEach(c=>{c.g.position.x+=dt*c.speed;if(c.g.position.x>65)c.g.position.x=-65;});
    if(s.celebrateTimer>0)s.celebrateTimer=Math.max(0,s.celebrateTimer-dt);
    const celeb=s.celebrateTimer>0?Math.min(1,s.celebrateTimer*.55):0;
    s.vehicles.forEach(v=>{
      v.g.position.z+=v.dir*v.speed*dt;
      if(v.g.position.z>59)v.g.position.z=-55;
      if(v.g.position.z< -59)v.g.position.z=55;
      if(v.hydraulics&&v.body){
        const hop=Math.abs(Math.sin(s.time*(celeb>0?7.5:2.4)+v.phase));
        v.body.position.y=(.04+.14*celeb)*Math.pow(hop,1.35);
        v.body.rotation.x=Math.sin(s.time*3.8+v.phase)*(.025+.06*celeb);
      }
    });
    birds(s,dt);
    if(s.name==="outdoorSunny"){
      const targetP=clamp01(progress);
      if(s.viceProgress===undefined){s.viceProgress=targetP;s.viceProgressVel=0;}
      if(dt<=0){s.viceProgress=targetP;s.viceProgressVel=0;}
      else{
        const isBattle=typeof G!=="undefined"&&!!G&&G.mode==="battle";
        const st=isBattle?6.0:2.6,maxSpd=isBattle?.020:.065,omega=2/st,x=omega*dt;
        const exp=1/(1+x+0.48*x*x+0.235*x*x*x);
        const change=THREE.MathUtils.clamp(s.viceProgress-targetP,-maxSpd*st,maxSpd*st);
        const clampedT=s.viceProgress-change;
        const temp=(s.viceProgressVel+omega*change)*dt;
        s.viceProgressVel=(s.viceProgressVel-omega*temp)*exp;
        let out=clampedT+(change+temp)*exp;
        if((targetP-s.viceProgress>0)===(out>targetP)){out=targetP;s.viceProgressVel=0;}
        s.viceProgress=clamp01(out);
      }
      const p=s.viceProgress,u=p*3,idx=Math.min(2,Math.floor(u));
      s.viceSkyColor.copy(s.viceColors[idx]).lerp(s.viceColors[idx+1],u-idx);
      scene.background.copy(s.viceSkyColor);scene.fog.color.copy(s.viceSkyColor).lerp(s.viceFogTint,.22);
      if(s.sky){const attr=s.sky.geometry.attributes.color;for(let j=0;j<attr.count;j++){const a=j*3,base=s.skyBase;s.skyVertex.setRGB(base[a],base[a+1],base[a+2]).lerp(s.viceSkyColor,clamp01(.15+p*.92));attr.setXYZ(j,s.skyVertex.r,s.skyVertex.g,s.skyVertex.b);}attr.needsUpdate=true;}
      let on=0;
      s.lights.forEach((l,li)=>{
        const t=clamp01((p-l.threshold)/.12);
        const flash=celeb>0?(.22*Math.sin(s.time*12+li)):0;
        const sc=.16+t*.92+Math.max(0,flash);
        if(l.baseColor)l.mesh.material.color.copy(l.baseColor).multiplyScalar(sc);
        else l.mesh.material.color.setScalar(clamp01(sc));
        if(t>.5)on++;
      });
      s.root.userData.litWindows=on;
      s.realLights.forEach(l=>{l.intensity=clamp01((p-.32)/.35)*1.35+celeb*.55;});
      ambient.intensity=.36-p*.10;hemi.intensity=.55-p*.18;
      sun.intensity=.95-p*.70;
      sun.color.setHex(p<.35?0xffe4ad:(p<.72?0xff7aa8:0x7a90c8));
      sun.position.set(-12-p*10,Math.max(3.5,22-p*17),14-p*32);
      s.clouds.forEach(c=>{const cm=c.g.children[0].material;if(cm)cm.color.copy(s.viceSkyColor).lerp(s.viceFogTint,.32);});
      if(s.gator){
        s.gator.tail.rotation.y=Math.sin(s.time*(celeb>0?6.8:1.9))*(.14+celeb*.18);
        s.gator.jaw.rotation.x=celeb>0?(Math.max(0,Math.sin(s.time*11))*.42*celeb):(.025+.025*Math.sin(s.time*1.3));
      }
      if(s.viceStars){
        const lit=celeb>0?5:Math.min(5,1+Math.floor(p*4.99));
        s.viceStars.forEach((sm,si)=>{
          if(si<lit){
            if(celeb>.25)sm.material.color.setHex(((Math.floor(s.time*8)+si)%2)?0xff2e55:0x20d8ff);
            else sm.material.color.setHex(0xffd23f);
          }else sm.material.color.setHex(0x2b3240);
        });
      }
      if(s.chopper){
        const ch=s.chopper,ct=s.time*.32;
        const nx=Math.sin(ct)*26,nz=-52+Math.sin(ct*2)*7,dx=Math.cos(ct)*26*.32,dz=Math.cos(ct*2)*14*.32;
        ch.g.position.set(nx,24+Math.cos(s.time*.5)*1.4,nz);
        ch.g.rotation.y=Math.atan2(dx,dz);ch.g.rotation.x=.10;
        ch.mainRotor.rotation.y+=dt*18;ch.tailRotor.rotation.x+=dt*26;
        const strobe=Math.sin(s.time*(celeb>0?18:7));
        ch.redStrobe.visible=strobe>0;ch.blueStrobe.visible=strobe<=0;
        ch.beamCone.rotation.x=Math.sin(s.time*1.1)*.16;ch.beamCone.rotation.z=Math.cos(s.time*.8)*.22;
        ch.beamMat.uniforms.uOpacity.value=clamp01((p-.28)/.35)*.28+celeb*.12;
      }
      updateViceAtmosphere(s,dt,p);
      document.documentElement.dataset.environmentPhase=p<.25?"tropical":p<.5?"goldenDusk":p<.78?"magentaRush":"viceNight";
    }else if(s.name==="beachSunset"){
      const targetP=clamp01(progress);
      if(s.beachProgress===undefined){s.beachProgress=targetP;s.beachProgressVel=0;}
      if(dt<=0){s.beachProgress=targetP;s.beachProgressVel=0;}
      else{
        const isBattle=typeof G!=="undefined"&&!!G&&G.mode==="battle";
        const st=isBattle?6.0:2.6,maxSpd=isBattle?.020:.065,omega=2/st,x=omega*dt;
        const exp=1/(1+x+0.48*x*x+0.235*x*x*x);
        const change=THREE.MathUtils.clamp(s.beachProgress-targetP,-maxSpd*st,maxSpd*st);
        const clampedT=s.beachProgress-change;
        const temp=(s.beachProgressVel+omega*change)*dt;
        s.beachProgressVel=(s.beachProgressVel-omega*temp)*exp;
        let out=clampedT+(change+temp)*exp;
        if((targetP-s.beachProgress>0)===(out>targetP)){out=targetP;s.beachProgressVel=0;}
        s.beachProgress=clamp01(out);
      }
      const p=s.beachProgress,u=p*3,i=Math.min(2,Math.floor(u));s.skyColor.copy(s.nightColors[i]).lerp(s.nightColors[i+1],u-i);scene.background.copy(s.skyColor);scene.fog.color.copy(s.skyColor).lerp(s.fogTint,.2);
      if(s.sky){const attr=s.sky.geometry.attributes.color;for(let j=0;j<attr.count;j++){const a=j*3,base=s.skyBase;s.skyVertex.setRGB(base[a],base[a+1],base[a+2]).lerp(s.skyColor,clamp01(.18+p*.92));attr.setXYZ(j,s.skyVertex.r,s.skyVertex.g,s.skyVertex.b);}attr.needsUpdate=true;}
      s.sunDisc.position.y=7.5-p*10;s.sunDisc.material.opacity=1-clamp01((p-.48)/.25);
      if(s.oceanShader){s.oceanShader.uniforms.uTime.value=s.time;s.oceanShader.uniforms.uProgress.value=p;}
      if(s.surfers)s.surfers.forEach(sf=>{
        const ph=s.time*sf.speed+sf.phase;
        sf.g.position.x=sf.baseX+Math.sin(ph*.45)*4.2;
        sf.g.position.z=sf.baseZ+Math.cos(ph*.38)*1.8;
        sf.g.position.y=-1.06+Math.sin(sf.g.position.z*.26+s.time*1.35)*.22;
        sf.g.rotation.z=Math.sin(ph*.45)*.22;
        sf.g.rotation.x=Math.cos(ph*.9)*.12;
      });
      if(s.flamingos)s.flamingos.forEach(f=>{
        if(f.mode==="wade"){
          f.neckPivot.rotation.x=Math.max(0,Math.sin(s.time*1.4+f.phase))*.45;
          const flap=celeb>0?(Math.abs(Math.sin(s.time*11+f.phase))*.48*celeb):0;
          f.wingL.rotation.z=.45+flap;f.wingR.rotation.z=-.45-flap;
        }else{
          f.g.position.x+=f.speed*dt*(1+celeb*.35);
          if(f.g.position.x>68)f.g.position.x=-68;
          f.g.position.y=f.baseY+Math.sin(s.time*2.2+f.phase)*.35;
          const w=Math.sin(s.time*7.5+f.phase)*.55;
          f.wingL.rotation.z=w;f.wingR.rotation.z=-w;
        }
      });
      if(s.speedboats)s.speedboats.forEach(sb=>{
        sb.g.position.x+=sb.dir*sb.speed*dt*(1+celeb*.75);
        if(sb.g.position.x>78)sb.g.position.x=-78;
        if(sb.g.position.x< -78)sb.g.position.x=78;
        sb.g.position.y=-1.18+Math.sin(s.time*3.2+sb.phase)*.14+celeb*.12;
        sb.g.rotation.z=sb.dir*(.04+.10*celeb+Math.sin(s.time*3.0+sb.phase)*.03);
        sb.wakeMat.opacity=.46+celeb*.32+.1*Math.sin(s.time*5+sb.phase);
      });
      if(s.blimp){
        s.blimp.g.position.x+=s.blimp.speed*dt;
        if(s.blimp.g.position.x>75)s.blimp.g.position.x=-75;
        s.blimp.g.position.y=25+Math.sin(s.time*.4)*.75;
      }
      let on=0;
      s.lights.forEach(l=>{
        const t=clamp01((p-l.threshold)/.07);
        const sc=.12+t*.92+celeb*.20;
        if(l.baseColor)l.mesh.material.color.copy(l.baseColor).multiplyScalar(sc);
        else l.mesh.material.color.setScalar(clamp01(sc));
        if(t>.5)on++;
      });
      s.root.userData.litWindows=on;
      s.realLights.forEach(l=>l.intensity=clamp01((p-.48)/.3)*1.35+celeb*.45);
      ambient.intensity=.36-p*.08;hemi.intensity=.52-p*.15;sun.intensity=1.25-p*.92;sun.color.setHex(p>.6?0x9aa9c4:0xffbe78);
      sun.position.set(-22,Math.max(1.8,8.5-p*6.7),-36);
      s.tmpCloudTint.copy(s.skyColor).lerp(p<.55?s.cloudDayTint:s.cloudNightTint,.38);
      s.clouds.forEach(c=>c.g.children[0].material.color.copy(s.tmpCloudTint));
      updateViceAtmosphere(s,dt,p);
      document.documentElement.dataset.environmentPhase=p<.25?"golden":p<.5?"sunset":p<.75?"dusk":"night";
    }else s.lights.forEach(l=>l.mesh.material.color.setScalar(s.name==="rainyCourt"?.9:.18));
  }
  window.AIBAWorldPlaces={enabled,build,update,restore,palettes,rng,hoopImpact};
})();
