/* Snow on the court is a visual layer. Keep the shared ball, floor and hoop collision shapes. */
(function(global){
  "use strict";
  const venue="christmasEve",V=(x,y,z)=>new THREE.Vector3(x,y,z),tau=Math.PI*2;
  const smooth=THREE.MathUtils.smoothstep,clamp=THREE.MathUtils.clamp,lerp=THREE.MathUtils.lerp;
  const matte=(color,roughness=.91)=>new THREE.MeshStandardMaterial({color,roughness});
  const active=()=>environmentRoot.userData.placeState?.christmas;
  const playable=()=>G.state==="round"||G.state==="tiebreak"||G.state==="rackrush"||G.state==="battle"||G.state==="lastshot";
  let giftKit,emptyBall,architectureFile;
  function mesh(root,geometry,material,x=0,y=0,z=0){
    const item=new THREE.Mesh(geometry,material);
    item.position.set(x,y,z);
    root.add(item);
    return item;
  }
  function box(root,mat,x,y,z,w,h,d){
    return mesh(root,new THREE.BoxGeometry(w,h,d),mat,x,y,z);
  }
  function tube(root,mat,points,r,segments=18){
    return mesh(root,new THREE.TubeGeometry(new THREE.CatmullRomCurve3(points),segments,r,6),mat);
  }
  function place(root,name,x,y,z,turn=0){
    const group=new THREE.Group();
    group.name=name;group.position.set(x,y,z);group.rotation.y=turn;root.add(group);
    return group;
  }

  function gifts(){
    if(giftKit)return giftKit;
    const side=.236,geo=new THREE.BoxGeometry(side,side,side,6,6,6),p=geo.attributes.position;
    const v=V(0,0,0),inner=V(0,0,0);
    for(let i=0;i<p.count;i++){
      v.fromBufferAttribute(p,i);inner.copy(v).clampScalar(-.077,.077);
      v.sub(inner).setLength(.041).add(inner);
      p.setXYZ(i,v.x,v.y,v.z);
    }
    geo.computeVertexNormals();
    const wrap=color=>pixTex(128,128,(g,w,h)=>{
      let rr=courtWoodRng(6253);
      g.fillStyle=color;g.fillRect(0,0,w,h);
      for(let i=0;i<1700;i++){
        g.fillStyle=rr()>.44?"#fff1ce11":"#07111d1a";
        g.fillRect(rr()*w,rr()*h,1+rr()*1.5,1);
      }
      for(let x=10;x<w;x+=18)for(let y=8;y<h;y+=17){
        g.fillStyle="#e8b57551";g.fillRect(x,y,1.4,1.4);
      }
      const ribbon=g.createLinearGradient(55,0,74,0);
      ribbon.addColorStop(0,"#aa7539");ribbon.addColorStop(.22,"#eac787");ribbon.addColorStop(.47,"#c79653");
      ribbon.addColorStop(.77,"#f1d191");ribbon.addColorStop(1,"#996435");
      g.fillStyle=ribbon;g.fillRect(54,0,21,h);
      g.save();g.translate(128,0);g.rotate(Math.PI/2);g.fillStyle=ribbon;g.fillRect(54,0,21,h);g.restore();
      g.fillStyle="#59302376";g.fillRect(0,9,w,2);
      g.fillStyle="#fff0d040";g.fillRect(0,11,w,1);
    },{smooth:true,mipmaps:true});
    const paper=color=>new THREE.MeshPhysicalMaterial({map:wrap(color),roughness:.64,sheen:.28,sheenRoughness:.68,sheenColor:0xffbf8a});
    const bowPoints=Array.from({length:25},(_,i)=>{
      const a=i*tau/24;
      return V(.070*Math.sin(a),.128+.028*Math.abs(Math.sin(a)),.045*Math.sin(2*a));
    });
    giftKit={geo,red:paper("#992638"),fir:paper("#375b50"),gold:paper("#9f532c"),
      bow:new THREE.TubeGeometry(new THREE.CatmullRomCurve3(bowPoints),22,.0065,5),
      ribbon:new THREE.MeshStandardMaterial({color:0xebc176,roughness:.43,metalness:.25})};
    return giftKit;
  }
  function dressBall(ball,on){
    const old=ball.userData.christmasGift;
    if(!on){
      if(old){
        ball.remove(old);delete ball.userData.christmasGift;ball.geometry=ballGeo;
      }
      return ball;
    }
    const kit=gifts(),paper=ball.material===matDeep?kit.fir:ball.material===matGold?kit.gold:kit.red;
    if(old){old.material=paper;return ball;}
    if(!emptyBall){
      emptyBall=new THREE.BufferGeometry();
      emptyBall.setAttribute("position",new THREE.Float32BufferAttribute([],3));
      emptyBall.setDrawRange(0,0);
    }
    ball.geometry=emptyBall;
    const parcel=mesh(ball,kit.geo,paper);
    parcel.name="christmasGiftBall";parcel.castShadow=ball.castShadow;
    mesh(parcel,kit.bow,kit.ribbon);
    ball.userData.christmasGift=parcel;
    return ball;
  }
  function syncBalls(name){
    scene.traverse(o=>{if(o.isMesh&&(o.geometry===ballGeo||o.userData.christmasGift))dressBall(o,name===venue);});
  }
  function displayBall(ball){
    return dressBall(ball,currentScenePreset===venue);
  }

  const height=(x,z)=>{
    const edge=Math.max(Math.abs(x)-10,COURT.floorMinZ-z,z-COURT.floorMaxZ);
    const berm=smooth(edge,0,6)*(.36+.28*Math.sin(x*.71+z*.49)+.24*Math.cos(x*.32-z*.68));
    const hills=smooth(edge,6,75)*(2.5+2.1*Math.sin(x*.11+z*.073)+1.65*Math.cos(x*.044-z*.18));
    const valley=smooth(-z,19,65)*1.8*Math.exp(-x*x/270);
    return -.095+berm+hills-valley;
  };
  function terrain(state){
    const geo=new THREE.PlaneGeometry(200,178,125,110);
    geo.rotateX(-Math.PI/2);geo.translate(0,0,-47);
    const attr=geo.attributes.position,cols=[],a=new THREE.Color(0xa5bad1),b=new THREE.Color(0x6d829d),c=new THREE.Color();
    for(let i=0;i<attr.count;i++){
      const x=attr.getX(i),z=attr.getZ(i);
      attr.setY(i,height(x,z));
      c.copy(a).lerp(b,.24+.12*Math.sin(x*.22+z*.19)+.11*Math.cos(x*.35-z*.28)+.05*Math.sin(x*1.8+z*1.7));
      cols.push(c.r,c.g,c.b);
    }
    geo.setAttribute("color",new THREE.Float32BufferAttribute(cols,3));geo.computeVertexNormals();
    const ground=mesh(state.root,geo,new THREE.MeshStandardMaterial({vertexColors:true,roughness:1}));
    ground.name="christmasSnowbanks";ground.receiveShadow=true;
  }

  function firTexture(snow){
    const random=courtWoodRng(24655);
    return pixTex(512,256,(ctx,w,h)=>{
      const twig=(x0,y0,x1,y1,stroke,width)=>{
        ctx.strokeStyle=stroke;ctx.lineWidth=width;ctx.lineCap="round";
        ctx.beginPath();ctx.moveTo(x0,y0);ctx.quadraticCurveTo((x0+x1)*.5,y0*.43+y1*.57-3,x1,y1);ctx.stroke();
      };
      const palette=["#314f43","#48664c","#1d362e","#526d55","#344f42","#29483b"];
      for(let i=0;i<32;i++){
        const u=.08+i*.027,x0=w*u,y0=h*.52-18*Math.sin(u*2.3);
        const side=i%2===0?-1:1,length=88*Math.sin(Math.PI*(.105+.87*u))*(.83+random()*.30);
        const x1=x0+length*.70,y1=y0+side*length*.92;
        if(snow){
          if(i<2||i%6===5)continue;
          const n=17+Math.floor(random()*15);
          for(let m=0;m<n;m++){
            const p=.16+random()*.70,r=(3.7+random()*7.4)*(1.0-p*.55);
            ctx.fillStyle=m%3===0?"#d7e3f2":m%3===1?"#ecf1f9":"#bccde2";
            ctx.beginPath();
            ctx.ellipse(x0+(x1-x0)*p+(random()-.5)*14, y0+(y1-y0)*p+(random()-.5)*9,r*1.92,r,side*.21,0,tau);
            ctx.fill();
          }
          continue;
        }
        twig(x0,y0,x1,y1,i%2===0?"#455243":"#5b5744",2.0);
        for(let j=0;j<34;j++){
          const at=.04+j*.027,px=lerp(x0,x1,at),py=lerp(y0,y1,at);
          const span=(9+random()*17)*(1-at*.65);
          const shade=palette[(i+j)%palette.length];
          const tilt=(j%2===0?-1:1);
          twig(px,py,px+span*(.47+random()),py+tilt*span,shade,1.3+random()*2.8);
          if(j%2===1)twig(px+3,py-2,px+span*1.08,py+tilt*span*.70,palette[(i+j+2)%palette.length],1.3+random()*2);
        }
      }
      if(!snow)twig(11,h*.53,w-12,h*.47,"#514a3c",3.4);
    },{smooth:true,mipmaps:true});
  }

  function needles(seed,slim,reduced=false,cedar=true,profile=null){
    const random=courtWoodRng(seed),foliage=[],snow=[],bark=[],barkUV=[],barkIndices=[],leafUV=[],snowUV=[];
    const center=y=>{
      if(profile){
        const t=lerp(profile.crownBase,1,y);
        return V(Math.sin(t*4.8)*t*.036*profile.lean/profile.crownWidth,y,Math.sin(t*3.6+1.5)*t*.020/profile.crownWidth);
      }
      const leader=smooth(y,.79,1);
      return V((.014*Math.sin(y*3.4)+.025*y)*y+leader*.041,y-leader*.010,.018*y*Math.sin(y*6.3));
    };
    const sides=reduced?7:11,rings=8;
    function barkVertex(y,u){
      const angle=u*tau;
      const width=(.0019+.025*(1-y)**1.16+.012*Math.exp(-y*31))*(1+.085*Math.cos(5*angle+seed+y*7));
      bark.push(...center(y).add(V(Math.cos(angle)*width,0,Math.sin(angle)*width)).toArray());
      barkUV.push(u*2,y*5.7);
    }
    for(let layer=0;layer<=rings;layer++){
      for(let i=0;i<=sides;i++)barkVertex((layer/rings)**1.7,i/sides);
    }
    for(let layer=0;layer<rings;layer++){
      for(let i=0;i<sides;i++){
        const a=layer*(sides+1)+i,b=a+sides+1;
        barkIndices.push(a,b,a+1,b,b+1,a+1);
      }
    }
    function sprig(root,end,side,width,roll){
      for(const [points,uv,cap] of [[foliage,leafUV,false],[snow,snowUV,true]]){
        const base=root.clone(),tip=end.clone(),foot=side.clone().multiplyScalar(width*.64),crown=side.clone().multiplyScalar(width);
        foot.y+=width*roll*.50;crown.y+=width*roll;
        if(cap){base.y+=.009;tip.y+=.008;}
        const middle=base.clone().lerp(tip,.58);
        middle.y+=(cap?.009:.003)+(cedar?width*.31:0);
        const corners=[base.clone().sub(foot),base.clone().add(foot),
          middle.clone().sub(crown),middle.clone().add(crown),tip.clone().sub(foot),tip.clone().add(foot)];
        const coords=[[0,0],[0,1],[.58,0],[.58,1],[1,0],[1,1]];
        for(const i of [0,1,3,0,3,2,2,3,5,2,5,4]){
          points.push(...corners[i].toArray());uv.push(...coords[i]);
        }
      }
    }
    const layers=reduced?10:16;
    for(let layer=0;layer<layers;layer++){
      const up=layer/layers,baseY=(cedar&&!slim?.18:.12)+(cedar&&!slim?.77:.83)*up,arms=reduced?4:up<.56?7:5;
      for(let arm=0;arm<arms;arm++){
        const a=layer*2.395+arm*tau/arms+(random()-.5)*.59;
        const crownWidth=profile?Math.sin((.21+.78*up)*Math.PI)**.64*.79+.17:(1-up)**(slim?1.28:.78);
        const width=(.31*crownWidth+.018)*(.70+random()*.39);
        const out=V(Math.cos(a),0,Math.sin(a)),side=V(-Math.sin(a),0,Math.cos(a)),root=center(baseY);
        root.y+=(random()-.50)*.046;
        const end=root.clone().addScaledVector(out,width);
        end.y+=width*(cedar?-.16:up>.65?.24:-.22)+(random()-.5)*.054;
        sprig(root,end,side,width*.42,(random()-.5)*1.0);
        for(const j of reduced?[1]:[-1,1]){
          const off=.20+random()*.27;
          const fork=root.clone().lerp(end,off),edge=end.clone().addScaledVector(out,-width*.14);
          edge.addScaledVector(side,j*width*(.25+.24*random()));
          edge.y+=width*(random()-(cedar?.68:.28))*.31;
          sprig(fork,edge,side,width*.29,j*(.46+random()*.75));
        }
      }
    }
    for(let layer=0;layer<4;layer++){
      const y=.884+layer*.031;
      for(let arm=0;arm<(reduced?3:5);arm++){
        const a=layer*2.4+arm*2.1+random()*.5;
        const r=(profile?.123:.095)*(1-layer*.20)*(.7+random()*.55);
        const start=center(y),end=center(Math.min(1.002,y+.04+random()*.021));
        end.x+=Math.cos(a)*r;end.z+=Math.sin(a)*r;
        sprig(start,end,V(-Math.sin(a),0,Math.cos(a)),r*.45,(random()-.4)*.9);
      }
    }
    return [[foliage,leafUV],[snow,snowUV],[bark,barkUV]].map(([points,uv])=>{
      const geo=new THREE.BufferGeometry();
      geo.setAttribute("position",new THREE.Float32BufferAttribute(points,3));
      geo.setAttribute("uv",new THREE.Float32BufferAttribute(uv,2));
      if(uv===barkUV)geo.setIndex(barkIndices);
      geo.computeVertexNormals();
      if(uv===barkUV){
        const normals=geo.getAttribute("normal"),first=new THREE.Vector3(),last=new THREE.Vector3();
        for(let layer=0;layer<=rings;layer++){
          const a=layer*(sides+1),b=a+sides;
          first.fromBufferAttribute(normals,a).add(last.fromBufferAttribute(normals,b)).normalize();
          normals.setXYZ(a,first.x,first.y,first.z);normals.setXYZ(b,first.x,first.y,first.z);
        }
      }
      return geo;
    });
  }
  // Stable grove groups give each age layer its own spacing and keep the court's sightline open.
  function groveLayout(random,mobile,hero){
    const champions=[
      [-14.4,-14.4,46.8,.29,.91],[14.8,-16.1,31.2,1.74,1.14],
      [-18.5,-23.5,24.5,.94,.83],[20.8,-23.8,48.3,1.15],[-10.9,-29.8,17.6,2.4,.79],
      [12.4,-32.4,27.8,.36],[-24.8,-33.4,51.6,2.19],[22.9,-38.1,35.3,.75],
      [-18.8,-40.5,31.7,1.26],[8.0,-47.2,53.6,.48],[-8.7,-48.5,41.6,2.13],
      [-17.1,5.7,28.0,.26],[18.1,5.8,41.9,2.63]
    ];
    const giants=[...champions],cedars=[[],[]],near=[];
    const oldGroves=[[-29,-18],[31,-19],[-36,-34],[35,-30],[-26,-53],[21,-53],
      [-41,-65],[42,-63],[-13,-80],[12,-92],[-47,-105],[49,-102]];
    const placements=(center,count,radius,put)=>{
      const golden=Math.PI*(3-Math.sqrt(5)),phase=random()*tau;
      for(let i=0;i<count;i++){
        const offset=radius*Math.sqrt((i+.5)/count)*(.78+random()*.37),a=phase+i*golden;
        put(center[0]+Math.cos(a)*offset,center[1]+Math.sin(a)*offset);
      }
    };
    for(const center of oldGroves){
      placements(center,mobile?4:6,12,(x,z)=>{
        if(giants.some(t=>Math.hypot(x-t[0],z-t[1])<4.1))return;
        giants.push([x,z,15+42*random()**1.36,random()*tau]);
      });
    }
    const safe=(x,z)=>Math.hypot(x-hero[0],z-hero[1])>3.1&&Math.hypot(x-10.1,z+19.2)>4.5&&
      Math.hypot(x-9.4,z+10.6)>3.3&&(z<-20||Math.abs(x)>10.8)&&
      (z<-32||Math.abs(x)>6.5)&&!giants.some(t=>Math.hypot(x-t[0],z-t[1])<1.65);
    for(const [index,anchor] of giants.entries()){
      placements(anchor,index<13?(mobile?5:9):mobile?2:4,index<13?7.4:10,(x,z)=>{
        if(!safe(x,z)||cedars.some(group=>group.some(t=>Math.hypot(x-t[0],z-t[1])<1.28)))return;
        const age=random();
        const scale=index<13?1.7+9.4*age**1.95:2.2+11.6*age**1.8;
        const tree=[x,z,scale,random()*tau];
        cedars[scale>=4.4?0:1].push(tree);
        if(z>-28&&Math.hypot(x,z+12)<26)near.push(tree);
      });
    }
    cedars[0].push(hero);
    near.unshift(hero);
    return {giants,cedars,near:near.slice(0,mobile?7:13)};
  }

  function forestWind(material,state,amplitude){
    material.onBeforeCompile=shader=>{
      shader.uniforms.christmasWind=state.forestWind;
      shader.uniforms.christmasBreeze={value:state.windDirection};
      shader.vertexShader="uniform vec2 christmasWind,christmasBreeze;\n"+shader.vertexShader.replace("#include <begin_vertex>", /* glsl */`
        #include <begin_vertex>
        #ifdef USE_INSTANCING
          vec2 anchor=instanceMatrix[3].xz;
          float sway=sin(christmasWind.x*1.38+dot(anchor,vec2(.14,.087)));
          float gust=clamp(.34+christmasWind.y*.73+.31*sway,.08,1.22);
          float crown=pow(clamp(position.y,0.0,1.0),1.55);
          mat2 worldToTree=transpose(mat2(normalize(instanceMatrix[0].xz),normalize(instanceMatrix[2].xz)));
          vec2 wind=worldToTree*christmasBreeze;
          transformed.xz+=${amplitude.toFixed(4)}*crown*gust*(wind*(.55+.45*sway)+.18*wind.yx*sin(christmasWind.x+anchor.y*.32));
        #endif
      `);
    };
    material.customProgramCacheKey=()=>"christmas-fir-wind-"+amplitude;
  }

  function barkMaterial(species,bumpScale,vertexColors=false){
    const loader=new THREE.TextureLoader();
    const load=(suffix,colorSpace)=>{
      const map=loader.load(`assets/christmas/${species}-bark${suffix}.png`);
      map.colorSpace=colorSpace;
      map.wrapS=map.wrapT=THREE.RepeatWrapping;
      map.anisotropy=4;
      return map;
    };
    return new THREE.MeshStandardMaterial({map:load("",THREE.SRGBColorSpace),
      bumpMap:load("-height",THREE.NoColorSpace),bumpScale,roughness:.96,vertexColors});
  }

  const sequoiaProfiles=[
    {seed:218,lean:.71,crownBase:.50,crownWidth:.63,fire:.079,knot:[.22,.20]},
    {seed:672,lean:-1.25,crownBase:.37,crownWidth:.70,knot:[.601,.093]},
    {seed:419,lean:1.47,crownBase:.44,crownWidth:.54,knot:[.41,.259]}
  ];
  function sequoiaStem(profile,reduced){
    const {seed,lean,crownBase,fire,knot}=profile;
    const random=courtWoodRng(seed),positions=[],uv=[],indices=[],colors=[];
    const center=y=>V(Math.sin(y*4.8)*y*.036*lean,y,Math.sin(y*3.6+1.5)*y*.020);
    const n=reduced?15:44,curves=reduced?18:43;
    const split=random()*8.6;
    const hue=new THREE.Color(),char=new THREE.Color(0x644d40),edge=new THREE.Color(0xffd5b0),wet=new THREE.Color(0xc4b0a4);
    const wrapDistance=(u,offset)=>Math.abs(u-offset-Math.round(u-offset));
    function trunk(t,a){
      const y=t**1.62*.974,u=a/tau;
      const r=.042*(1-t)**.69+.0008+.049*Math.exp(-y*35);
      const flutes=1+.100*Math.sin(a*11+y*8+split)+.056*Math.sin(a*17-y*19)+.15*Math.exp(-y*15)*Math.cos(a*7+split);
      const knotEdge=Math.hypot(wrapDistance(u,knot[0]+.035*(y-knot[1]))/.041,(y-knot[1])/.040);
      const scarWidth=.052*Math.max(.12,1-y/.156)**.7*(1+.12*Math.sin(y*96));
      const fireEdge=fire===undefined?Infinity:wrapDistance(u,fire+.038*Math.sin(y*29)+.008*Math.sin(y*81))/scarWidth;
      const fireTip=1-smooth(y,.112,.153);
      const hollow=Math.max(1-smooth(knotEdge,.26,.77),(1-smooth(fireEdge,.39,.93))*fireTip);
      const lip=Math.max(Math.exp(-((knotEdge-.95)**2)*21),Math.exp(-((fireEdge-.98)**2)*26)*fireTip);
      const radius=r*(flutes-.25*hollow+.08*lip);
      hue.setRGB(1,1,1).lerp(wet,(1-smooth(y,.006,.126))*(.35+.31*Math.sin(a*3+split)**2));
      hue.lerp(edge,.47*lip).lerp(char,.91*hollow);
      return center(y).add(V(radius*Math.cos(a),-.024*(1-smooth(t,0,.20)),radius*Math.sin(a)));
    }
    function skin(segments,rings,point,isTrunk=false){
      const start=positions.length/3;
      for(let j=0;j<=rings;j++)for(let i=0;i<=segments;i++){
        const p=point(j/rings,i*tau/segments);
        positions.push(...p.toArray());uv.push(i/segments*(isTrunk?3:1),isTrunk?p.y*5.8:j/rings);
        if(isTrunk)colors.push(hue.r,hue.g,hue.b);
        else colors.push(.74,.68,.65);
      }
      for(let j=0;j<rings;j++)for(let i=0;i<segments;i++){
        const p=start+j*(segments+1)+i,q=p+segments+1;
        indices.push(p,q,p+1,p+1,q,q+1);
      }
    }
    skin(n,curves,trunk,true);
    const roots=reduced?4:7;
    for(let i=0;i<roots;i++){
      const a=i*tau/roots+split+(random()-.5)*.38,reach=.090+random()*.045;
      const away=V(Math.cos(a),0,Math.sin(a)),cross=V(-Math.sin(a),0,Math.cos(a));
      skin(reduced?5:9,reduced?4:7,(t,u)=>{
        const point=center(0).addScaledVector(away,.034+t*reach).addScaledVector(cross,.016*Math.sin(t*Math.PI));
        const r=.020*(1-t)**1.71+.0015;
        return point.addScaledVector(cross,r*Math.cos(u)).add(V(0,.027*(1-t)**2-.021*t+.80*r*Math.sin(u),0));
      });
    }
    const branches=reduced?10:19;
    for(let i=0;i<branches;i++){
      const a=split+i*2.399,height=crownBase*.58+(i/branches)*(.84-crownBase*.58)+random()*.027;
      const reach=(i<6?.036:.069)+random()*.028;
      const away=V(Math.cos(a),0,Math.sin(a)),cross=V(-Math.sin(a),0,Math.cos(a));
      const root=center(height),rise=.038+random()*.038;
      skin(reduced?4:7,reduced?3:6,(t,u)=>{
        const radius=(i<6?.009:.007)*(1-t)**1.45+.0004;
        return root.clone().addScaledVector(away,t*reach).addScaledVector(cross,radius*Math.cos(u)+Math.sin(t*2.9)*reach*.10)
          .add(V(0,rise*t*t-.011*t+radius*Math.sin(u),0));
      });
    }
    const geo=new THREE.BufferGeometry();
    geo.setAttribute("position",new THREE.Float32BufferAttribute(positions,3));
    geo.setAttribute("color",new THREE.Float32BufferAttribute(colors,3));
    geo.setAttribute("uv",new THREE.Float32BufferAttribute(uv,2));geo.setIndex(indices);geo.computeVertexNormals();
    return geo;
  }

  function forestInstances(state,geometries,materials,trees,names,spread){
    const pose=new THREE.Object3D(),tint=new THREE.Color();
    geometries.forEach((geometry,kind)=>{
      if(!geometry)return;
      const list=new THREE.InstancedMesh(geometry,materials[kind],trees.length);
      list.name=names[kind];list.receiveShadow=true;
      for(const [i,[x,z,h,angle,width=.83+.29*Math.cos(x*.52+z*.36)**2]] of trees.entries()){
        pose.position.set(x,height(x,z)-.048,z);pose.rotation.y=angle;
        pose.scale.set(h*spread*width,h,h*spread*width);pose.updateMatrix();
        list.setMatrixAt(i,pose.matrix);
        list.setColorAt(i,tint.setScalar(.78+.20*Math.sin(x*2.97+z*.212)**2));
      }
      list.instanceMatrix.needsUpdate=true;list.instanceColor.needsUpdate=true;
      state.root.add(list);
    });
  }

  function nearCedarSprays(seed){
    const random=courtWoodRng(seed),data=[];
    for(let layer=0;layer<14;layer++){
      const level=.15+layer*.055;
      for(let i=0;i<6;i++){
        const angle=layer*2.399+i*tau/6+random()*.5,branch=.35*(1-level)**.83*(.72+random()*.36);
        const direction=V(Math.cos(angle),0,Math.sin(angle)),side=V(-Math.sin(angle),0,Math.cos(angle));
        for(let twig=0;twig<4;twig++){
          const along=.32+twig*.188;
          const root=direction.clone().multiplyScalar(branch*along).addScaledVector(side,(random()-.5)*branch*.45);
          root.y=level+(random()-.53)*.047-branch*along*.21;
          for(let j=0;j<19;j++){
            const spread=j%2===0?-1:1;
            const base=root.clone().addScaledVector(direction,branch*(j/19)*.20).addScaledVector(side,(random()-.5)*branch*.12);
            const point=base.clone().addScaledVector(direction,.014+random()*.018).addScaledVector(side,spread*(.008+random()*.014));
            point.y+=.005+random()*.009;
            const edge=base.clone().addScaledVector(side,spread*.0048);
            data.push(...base.toArray(),...edge.toArray(),...point.toArray());
          }
        }
      }
    }
    const geometry=new THREE.BufferGeometry();
    geometry.setAttribute("position",new THREE.Float32BufferAttribute(data,3));geometry.computeVertexNormals();
    return geometry;
  }
  function forest(state,random){
    const card={roughness:.97,side:THREE.DoubleSide,alphaTest:.43};
    const evergreen=new THREE.MeshStandardMaterial({...card,map:firTexture(false),color:0xc2d2c8});
    const pineSnow=new THREE.MeshStandardMaterial({...card,map:firTexture(true),color:0xa8b6cc,polygonOffset:true,polygonOffsetFactor:-1});
    const wireMat=matte(0x25332c);
    const hero=[-8.8,-15.7,6.65,-.19,1];
    const layout=groveLayout(random,state.mobile,hero),pose=new THREE.Object3D();
    const close=([x,z])=>Math.hypot(x,z+11)<(state.mobile?27:38);
    state.groves=layout;state.forestWind={value:new THREE.Vector2()};
    forestWind(evergreen,state,.067);forestWind(pineSnow,state,.067);
    const cedarBark=barkMaterial("cedar",.20);
    layout.cedars.forEach((trees,index)=>{
      for(const reduced of [false,true]){
        const entries=trees.filter(tree=>close(tree)!==reduced);
        if(!entries.length)continue;
        forestInstances(state,needles(821+index*786,index===1,reduced),[evergreen,pineSnow,cedarBark],entries,
          ["christmasCedarCanopy","christmasCedarSnow","christmasCedarTrunks"],index?.86:1.0);
      }
    });
    const redwood=barkMaterial("sequoia",.32,true);
    forestWind(redwood,state,.006);
    for(const reduced of [false,true]){
      for(const [i,profile] of sequoiaProfiles.entries()){
        const entries=layout.giants.filter((tree,index)=>{
          const variant=index<3?index:index%7===0?0:1+index%2;
          return variant===i&&close(tree)!==reduced;
        });
        if(!entries.length)continue;
        const [foliage,snow,trunk]=needles(3658+profile.seed,true,reduced,false,profile),crowns=[foliage,snow];
        trunk.dispose();
        for(const geo of crowns){
          geo.scale(profile.crownWidth,1-profile.crownBase,profile.crownWidth);
          geo.translate(0,profile.crownBase,0);
        }
        forestInstances(state,[sequoiaStem(profile,reduced),...crowns],[redwood,evergreen,pineSnow],entries,
          ["christmasSequoiaTrunks","christmasSequoiaCrown","christmasSequoiaCrownSnow"],1);
      }
    }
    forestInstances(state,needles(51781,true,true),[evergreen,pineSnow,cedarBark],AIBAChristmasWestie.bushes,
      ["westieCoverNeedles","westieCoverSnow","westieCoverStems"],1.45);
    const fineNeedles=new THREE.MeshStandardMaterial({color:0x355944,side:THREE.DoubleSide,roughness:.91});
    forestWind(fineNeedles,state,.067);
    forestInstances(state,[nearCedarSprays(2406)],[fineNeedles],layout.near,["christmasCedarSprays"],.98);
    const [x,z,h]=hero,base=height(x,z);
    const bulbs=[],ornaments=[];
    const starColor=new THREE.MeshBasicMaterial({color:new THREE.Color(2.6,1.14,.31)});
    const ruby=new THREE.MeshPhysicalMaterial({color:0x9d3142,roughness:.23,metalness:.37,clearcoat:.65});
    const brass=new THREE.MeshStandardMaterial({color:0xc49a54,roughness:.28,metalness:.55});
    const wire=[];
    for(let i=0;i<=132;i++){
      const f=i/132,y=.85+f*5.37,ang=i*.247,span=1.67*(1-f)**.79+.065;
      const tip=V(x+Math.cos(ang)*span,base+y,z+Math.sin(ang)*span*.87);
      wire.push(tip);
      if(i%2===0)bulbs.push(tip.clone());
      if(i%7===3)ornaments.push(tip.clone().add(V(0,-.13,0)));
    }
    tube(state.root,wireMat,wire,.009,160);
    function decorations(list,geo,mat,scale){
      const items=new THREE.InstancedMesh(geo,mat,list.length);
      list.forEach((p,i)=>{
        pose.position.copy(p);pose.scale.setScalar(scale*(.78+random()*.42));pose.updateMatrix();items.setMatrixAt(i,pose.matrix);
      });
      state.root.add(items);
      return items;
    }
    state.treeLights=decorations(bulbs,new THREE.SphereGeometry(1,7,5),starColor,.047);
    const bulbHalo=radialTexture("#ffc16a95","#ffc16a00");
    const haloMat=new THREE.SpriteMaterial({map:bulbHalo,transparent:true,depthWrite:false,blending:THREE.AdditiveBlending,opacity:.68});
    for(let i=1;i<bulbs.length;i+=3){
      const halo=new THREE.Sprite(haloMat);
      halo.position.copy(bulbs[i]);halo.scale.setScalar(.27);state.root.add(halo);
    }
    const treeFill=new THREE.PointLight(0xffa451,14,7,2);
    treeFill.position.set(x+.14,base+1.52,z+1.29);state.root.add(treeFill);
    state.treeFill=treeFill;
    decorations(ornaments.filter((_,i)=>i%3!==0),new THREE.SphereGeometry(1,10,7),ruby,.11);
    decorations(ornaments.filter((_,i)=>i%3===0),new THREE.SphereGeometry(1,10,7),brass,.095);
    const star=new THREE.Shape();
    for(let i=0;i<10;i++){
      const a=Math.PI/2+i*tau/10,r=i%2?.125:.29;
      const px=Math.cos(a)*r,py=Math.sin(a)*r;
      if(i===0)star.moveTo(px,py);else star.lineTo(px,py);
    }
    star.closePath();
    const starHeight=base+h+.12,starX=x+.29,starZ=z-.04;
    mesh(state.root,new THREE.ExtrudeGeometry(star,{depth:.04,bevelEnabled:true,bevelSegments:1,bevelThickness:.022,bevelSize:.02}),starColor,starX,starHeight,starZ);
    const starHalo=new THREE.Sprite(haloMat);
    starHalo.position.set(starX,starHeight,starZ);starHalo.scale.setScalar(1.14);state.root.add(starHalo);
    for(let i=0;i<7;i++){
      const px=x+(random()-.5)*2.7,pz=z+random()*1.7,parcel=mesh(state.root,gifts().geo.clone(),(i%2?gifts().red:gifts().fir).clone(),px,height(px,pz)+.19,pz);
      // Yard props own their materials; ball meshes continue to share the reusable gift texture.
      parcel.material.map=gifts()[i%2?"red":"fir"].map.clone();
      parcel.scale.set(1.55,1.4+i%3*.21,1.58);parcel.rotation.y=random()*.6;
    }
  }

  function radialTexture(center,edge){
    return pixTex(32,32,(ctx,w)=>{
      const gradient=ctx.createRadialGradient(w/2,w/2,0,w/2,w/2,w/2);
      gradient.addColorStop(0,center);gradient.addColorStop(1,edge);
      ctx.fillStyle=gradient;ctx.fillRect(0,0,w,w);
    },{smooth:true});
  }
  function agedWood(seed){
    const heightMap=document.createElement("canvas");heightMap.width=128;heightMap.height=384;
    const relief=heightMap.getContext("2d"),rand=courtWoodRng(seed);
    relief.fillStyle="#999999";relief.fillRect(0,0,128,384);
    const map=pixTex(128,384,(ctx,w,h)=>{
      ctx.fillStyle="#a6a7a5";ctx.fillRect(0,0,w,h);
      for(let i=0;i<180;i++){
        const x=rand()*w,y=rand()*h;
        ctx.strokeStyle=rand()>.55?"#45464247":"#dbdfda57";
        ctx.lineWidth=.5+rand()*1.8;ctx.beginPath();ctx.moveTo(x,y);
        ctx.quadraticCurveTo(x+(rand()-.5)*5,y+25,x+rand()*3,y+35+rand()*96);ctx.stroke();
      }
      for(let i=0;i<5;i++){
        const x=rand()*w,y=rand()*h;
        for(let j=1;j<6;j++){
          ctx.strokeStyle="#4b464155";ctx.lineWidth=.8;ctx.beginPath();ctx.ellipse(x+j*.3,y,j*.81,j*1.91,.13,0,tau);ctx.stroke();
        }
      }
      ctx.fillStyle="#393b3a62";ctx.fillRect(1,0,2,h);ctx.fillRect(w-3,0,3,h);
      AIBAModelDetail.dryWoodChecks(ctx,relief,rand,{x:0,y:0,width:w,height:h,vertical:true,count:5});
    },{smooth:true,mipmaps:true});
    return {map,bumpMap:new THREE.CanvasTexture(heightMap)};
  }
  function snowLump(root,snow,x,y,z,sx,sy,sz,phase=0){
    const g=new THREE.IcosahedronGeometry(1,2),p=g.attributes.position;
    for(let i=0;i<p.count;i++){
      const a=p.getX(i),b=p.getY(i),c=p.getZ(i);
      const n=1+.093*Math.sin(a*8+b*5+phase)*Math.cos(c*7-a*2);
      p.setXYZ(i,a*n,b*n,c*n);
    }
    g.computeVertexNormals();
    const item=mesh(root,g,snow,x,y,z);item.scale.set(sx,sy,sz);
    return item;
  }
  function architecture(state){
    const cabin=place(state.root,"christmasWarmCabin",10.1,height(10.1,-19.2)-.06,-19.2,-.18);
    const sleigh=place(state.root,"santaSleigh",9.4,Math.max(.001,height(9.4,-10.6)+.018),-10.6,-.63);
    const windows=new THREE.PointLight(0xff9951,13,6,2);
    windows.position.set(0,1.35,2.32);cabin.add(windows);state.windowLight=windows;
    const glass=new THREE.MeshBasicMaterial({color:new THREE.Color(2.13,.76,.13)});
    tube(sleigh,state.iron,[V(-1.55,1.08,.60),V(-1.52,1.37,.56),V(-1.52,1.38,.43),V(-1.52,1.30,.43)],.013,12);
    const lantern=place(sleigh,"sleighLantern",-1.52,1.2,.43);
    box(lantern,state.iron,0,-.12,0,.15,.045,.14);
    box(lantern,state.iron,0,.10,0,.17,.037,.16);
    box(lantern,glass,0,-.01,0,.12,.172,.11);
    for(const x of [-1,1])for(const z of [-1,1])box(lantern,state.iron,x*.06,-.012,z*.055,.012,.21,.012);
    lantern.add(new THREE.PointLight(0xff9a4e,1.7,2.3,2));
    const smokeMap=radialTexture("#b2badf69","#b2badf00");
    state.smoke=Array.from({length:6},(_,i)=>{
      const mat=new THREE.SpriteMaterial({map:smokeMap,transparent:true,depthWrite:false,color:0xaaaec9});
      const p=new THREE.Sprite(mat);p.position.set(1.41,5.2,-.31);cabin.add(p);
      return {p,phase:i/6};
    });
    // Parse a fresh scene when re-entering so disposing this venue never invalidates another instance.
    if(!architectureFile){
      architectureFile=fetch("assets/christmas/lodge-and-sleigh.glb")
        .then(response=>{
          if(!response.ok)throw Error("HTTP "+response.status);
          return response.arrayBuffer();
        }).catch(error=>{architectureFile=null;throw error;});
    }
    architectureFile.then(data=>{
      if(active()!==state)return null;
      return new THREE.GLTFLoader().parseAsync(data,"");
    }).then(gltf=>{
      if(!gltf)return;
      if(active()!==state){disposeEnvironmentRoot(gltf.scene);return;}
      const lodge=gltf.scene.getObjectByName("ChristmasLodge"),carriage=gltf.scene.getObjectByName("SantaSleigh");
      if(!lodge||!carriage){disposeEnvironmentRoot(gltf.scene);throw Error("Missing lodge or sleigh mesh");}
      for(const model of [lodge,carriage])model.traverse(o=>{
        if(o.isMesh){o.castShadow=true;o.receiveShadow=true;}
      });
      cabin.add(lodge);sleigh.add(carriage);
      state.architectureReady=true;
    }).catch(error=>console.warn("[Christmas court] Architecture:",error.message));
  }

  function court(state){
    const {root,random}=state,width=32,depth=COURT.floorMaxZ-COURT.floorMinZ;
    const geo=new THREE.PlaneGeometry(width,depth);geo.rotateX(-Math.PI/2);
    const mat=new THREE.MeshPhysicalMaterial({map:makeCourtTexture(venue),roughness:.69,clearcoat:.18,clearcoatRoughness:.52});
    const floor=mesh(root,geo,mat,0,.009,COURT.floorMinZ+depth*.5);floor.receiveShadow=true;floor.name="christmasThinSnowCourt";
    const canvas=document.createElement("canvas");canvas.width=512;canvas.height=576;
    const ctx=canvas.getContext("2d"),marks=new THREE.CanvasTexture(canvas);
    marks.minFilter=THREE.LinearFilter;marks.generateMipmaps=false;
    const snowTint=new THREE.Color(0xb9ccdf);
    mat.addEventListener("dispose",()=>marks.dispose());
    mat.onBeforeCompile=shader=>{
      shader.uniforms.christmasMarks={value:marks};
      shader.uniforms.christmasSnowTint={value:snowTint};
      shader.fragmentShader=/* glsl */`
        uniform sampler2D christmasMarks;
        uniform vec3 christmasSnowTint;
        float snowHash(vec2 p){return fract(sin(dot(p,vec2(127.1,311.7)))*43758.5453);}
        float snowNoise(vec2 p){
          vec2 i=floor(p),u=fract(p);u=u*u*(3.0-2.0*u);
          return mix(mix(snowHash(i),snowHash(i+vec2(1.,0.)),u.x),
            mix(snowHash(i+vec2(0.,1.)),snowHash(i+vec2(1.,1.)),u.x),u.y);
        }
      `+shader.fragmentShader.replace("#include <map_fragment>", /* glsl */`
        #include <map_fragment>
        vec2 snowPoint=vMapUv*vec2(32.0,36.0);
        float nearEdge=max(smoothstep(6.4,9.0,abs(snowPoint.x-16.0)),
          1.0-smoothstep(2.3,4.1,min(snowPoint.y,36.0-snowPoint.y)));
        float flecks=snowNoise(snowPoint*24.0);
        vec2 gustPoint=vec2(snowPoint.x+snowPoint.y*.45,snowPoint.y);
        float drift=.62*snowNoise(gustPoint*vec2(.78,.40))+.27*snowNoise(gustPoint*2.18)+.11*flecks;
        float cover=smoothstep(.33,.73,drift)*(.25+.70*nearEdge)+nearEdge*.16;
        cover+=(flecks-.50)*.044*smoothstep(.07,.42,cover);
        vec4 trace=texture2D(christmasMarks,vMapUv);
        cover=clamp(cover*(1.0-.94*trace.a)+trace.r*trace.a*.24,0.0,1.0);
        float mask=clamp(max(abs(snowPoint.x-16.)-12.25,max(1.05-snowPoint.y,snowPoint.y-34.9)),0.0,1.0);
        cover=mix(cover,1.0,mask);
        diffuseColor.rgb=mix(diffuseColor.rgb*(1.0-trace.a*.19),christmasSnowTint*(.72+flecks*.19),cover);
      `);
    };
    mat.customProgramCacheKey=()=>"christmas-thin-snow-r187";
    state.traces={ctx,marks,width,depth,tick:0,dirty:false};
    for(let i=0;i<35;i++){
      const side=i%2?1:-1,z=-13+random()*36,x=side*(8.48+random()*3.1);
      if(Math.hypot(x-9.45,z+10.6)<2.8)continue;
      snowLump(root,state.snow,x,height(x,z)-.065,z,.43+random()*1.28,.06+random()*.24,.44+random()*1.64,i);
    }
  }

  function trace(state,x,z,angle,type,strength,side=0){
    const layer=state.traces,{ctx,marks,width,depth}=layer;
    if(Math.abs(x)>width*.49||z<COURT.floorMinZ||z>COURT.floorMaxZ)return;
    const px=(x/width+.5)*ctx.canvas.width,pz=(z-COURT.floorMinZ)/depth*ctx.canvas.height;
    ctx.save();ctx.translate(px,pz);ctx.rotate(-angle);ctx.globalAlpha=clamp(.51+strength*.17,.5,.86);
    if(type==="shoe"){
      ctx.scale(side?-1:1,1);ctx.fillStyle="#242424";ctx.beginPath();
      ctx.moveTo(-1.35,2.42);
      ctx.bezierCurveTo(-2.0,1.6,-1.33,-.5,-1.45,-1.18);
      ctx.bezierCurveTo(-1.67,-2.60,-.75,-3.35,.46,-3.24);
      ctx.bezierCurveTo(1.65,-3.16,1.66,-1.43,1.07,-.35);
      ctx.bezierCurveTo(.63,.52,1.55,2.35,.85,2.68);ctx.closePath();ctx.fill();
      ctx.fillStyle="#9b9b9b";ctx.globalAlpha*=.56;
      for(const tread of [-2.13,-1.16,.68,1.69])ctx.fillRect(-.99,tread,1.7,.34);
    }else{
      const r=clamp(1.8+strength*.32,2,5),stamp=ctx.createRadialGradient(0,0,1,0,0,r);
      stamp.addColorStop(0,"#111");stamp.addColorStop(.55,"#292929e6");
      stamp.addColorStop(.80,"#9d9d9d84");stamp.addColorStop(1,"#aaa0");
      ctx.fillStyle=stamp;ctx.fillRect(-r,-r,r*2,r*2);
    }
    ctx.restore();marks.needsUpdate=true;layer.dirty=true;state.marks++;
  }

  function hoops(state,supports){
    const wood=state.wood,iron=state.iron,snow=state.snow;
    const boards=Array.from({length:7},(_,i)=>new THREE.MeshStandardMaterial({
      color:new THREE.Color(0xaeaaa5).multiplyScalar(.72+i%4*.085),...agedWood(893+i*631),bumpScale:.023,roughness:.91
    }));
    const target=new THREE.MeshStandardMaterial({color:0xd4cdc2,roughness:.88});
    state.hoops=supports.map(([z,dir],index)=>{
      const hoopZ=index?COURT.farHoopZ:HOOP.z;
      const stand=place(state.root,"christmasSteelStanchion",0,0,z,dir===1?0:Math.PI);
      tube(stand,iron,[V(.14,.11,-1.46),V(.13,1.15,-1.38),V(.09,2.42,-1.19),V(0,3.29,-.35),V(0,3.53,-.056)],.097,24).castShadow=true;
      tube(stand,iron,[V(.14,.68,-1.45),V(.08,1.69,-1.48),V(.01,2.68,-.67)],.041);
      const foot=z-dir*1.47;
      box(state.root,wood,dir*.14,.12,foot,.60,.24,.52);
      const panelRig=place(state.root,"christmasBoardFlex",0,3.45,z-dir*.06);
      const panel=place(panelRig,"christmasTimberBackboard",0,.10,dir*.082,dir>0?0:Math.PI);
      const rimLayer=place(state.root,"christmasRimAttachments",0,0,0);
      if(!index){
        AIBAHoopDynamics.bindSupport(state.root,stand,foot);
        AIBAHoopDynamics.bindBoard(state.root,panelRig);
        AIBAHoopDynamics.bindBoard(state.root,rimLayer,{followRim:true});
      }
      for(let i=0;i<7;i++){
        const rid=(i-3)*.261,w=.252+(i%3)*.003,h=1.055+(i%3)*.026;
        box(panel,boards[i],rid,.012+Math.sin(i*1.8)*.014,0,w,h,.076);
        for(const sy of [-1,1])mesh(panel,new THREE.SphereGeometry(.014,6,4),iron,rid-.021,sy*.395,.039);
      }
      box(panel,target,0,.11,.042,.535,.024,.008);
      box(panel,target,0,-.225,.042,.535,.024,.008);
      for(const side of [-1,1])box(panel,target,side*.265,-.058,.042,.024,.34,.008);
      const cap=place(panel,"christmasShedSnow",0,.58,0);
      const patches=Array.from({length:11},(_,i)=>{
        const restingY=Math.sin(i*2.3)*.021;
        const item=snowLump(cap,snow,(i-5)*.172,restingY,Math.sin(i*1.8)*.035,.158,.086+state.random()*.058,.091+state.random()*.052,i);
        return {item,height:item.scale.y,restingY,amount:1};
      });
      const frost=[];
      for(let i=0;i<15;i++){
        const a=i*tau/15,arc=i%4!==1;
        if(!arc)continue;
        const item=snowLump(rimLayer,snow,Math.cos(a)*.289,HOOP.y+.021,hoopZ+Math.sin(a)*.289,.029,.015,.031,i);
        frost.push({item,height:item.scale.y,restingY:item.position.y,amount:1});
      }
      const bells=[],brass=new THREE.MeshStandardMaterial({color:0xc69753,roughness:.32,metalness:.62});
      const profile=[[0,.033],[.019,.032],[.023,.02],[.028,-.007],[.038,-.023],[.041,-.027],[.039,-.034],[.030,-.034],[.027,-.018],[.016,.018],[0,.027]].map(([x,y])=>new THREE.Vector2(x,y));
      const bellGeo=new THREE.LatheGeometry(profile,14),clapperGeo=new THREE.SphereGeometry(.011,8,6);
      const tetherGeo=new THREE.CylinderGeometry(.005,.005,.047,6);
      for(const [i,a] of [0.12,2.52,5.04].entries()){
        const bell=place(rimLayer,"christmasChainBell",.317*Math.cos(a),HOOP.y-.049,hoopZ+.317*Math.sin(a));
        mesh(bell,tetherGeo,iron,0,-.018,0);
        mesh(bell,bellGeo,brass,0,-.069,0);
        mesh(bell,clapperGeo,iron,0,-.102,0);
        bells.push({bell,a,i});
      }
      return {hoopZ,dir,panel,patches,frost,bells,swing:0,kickTime:0,lastRing:-10};
    });
  }

  function particles(state){
    const count=state.mobile?920:1900;
    const positions=new Float32Array(count*3),seeds=new Float32Array(count),foreground=new Float32Array(count);
    for(let i=0;i<count;i++){
      positions[i*3]=(state.random()-.5)*61;
      positions[i*3+1]=state.random()*19;
      positions[i*3+2]=(i%5===0?-16:-7)+(state.random()-.5)*(i%5===0?65:39);
      seeds[i]=state.random();foreground[i]=i%3===0?1:0;
    }
    const snowGeo=new THREE.BufferGeometry();
    snowGeo.setAttribute("position",new THREE.BufferAttribute(positions,3));
    snowGeo.setAttribute("flake",new THREE.BufferAttribute(seeds,1));
    snowGeo.setAttribute("foreground",new THREE.BufferAttribute(foreground,1));
    const uniforms={time:{value:0},gust:{value:0},rate:{value:.6},pixel:{value:renderer.getPixelRatio()},
      drift:{value:state.windOffset},fall:{value:0},night:{value:0}};
    const snowMat=new THREE.ShaderMaterial({uniforms,transparent:true,depthWrite:false,
      vertexShader:/* glsl */`
        uniform float time,gust,rate,pixel,fall,night;
        uniform vec2 drift;
        attribute float flake,foreground;
        varying float snowAlpha,snowWarm;
        void main(){
          vec3 p=position;
          p.x=mod(p.x+30.5+drift.x*(.48+flake*.9),61.)-30.5;
          p.z=mod(p.z+47.+drift.y*(.48+flake*.9),75.)-47.;
          p.x+=sin(time*(.63+flake)+p.y+flake*19.)*(.13+gust*.72);
          p.z+=cos(time*(.70+flake)+p.y+flake*29.)*(.12+gust*.39);
          if(foreground>.5){
            p.x=mod(position.x+drift.x*(.56+flake*.92)-cameraPosition.x,29.)-14.5+cameraPosition.x;
            p.z=mod(position.z+drift.y*(.56+flake*.92)-cameraPosition.z,32.)-16.+cameraPosition.z;
          }
          p.y=mod(p.y-(time*.80+fall)*(.62+flake*1.14),19.)-.08;
          vec4 eye=modelViewMatrix*vec4(p,1.);
          gl_Position=projectionMatrix*eye;
          float distanceToCamera=-eye.z;
          gl_PointSize=clamp((23.+38.*flake+16.*gust)*pixel/max(distanceToCamera,2.),1.,8.0);
          snowWarm=exp(-dot(p-vec3(-8.,5.,-7.),p-vec3(-8.,5.,-7.))*.015)
            + exp(-dot(p-vec3(8.,5.,-7.),p-vec3(8.,5.,-7.))*.015);
          snowAlpha=(1.-smoothstep(16.,42.,distanceToCamera))*smoothstep(1.7,3.5,distanceToCamera)
            *smoothstep(0.,.65,p.y)*smoothstep(flake-.11,flake+.10,rate)*(.53+flake*.48)*mix(.92,1.12,night);
        }`,
      fragmentShader:/* glsl */`
        varying float snowAlpha,snowWarm;
        void main(){
          float radius=distance(gl_PointCoord,vec2(.5));
          gl_FragColor=vec4(mix(vec3(.80,.88,1.),vec3(1.,.87,.68),clamp(snowWarm,0.,1.)),
            (1.-smoothstep(.12,.50,radius))*snowAlpha);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }`});
    const flakes=new THREE.Points(snowGeo,snowMat);
    flakes.name="christmasFallingSnow";flakes.frustumCulled=false;state.root.add(flakes);
    const bits=new THREE.InstancedMesh(new THREE.IcosahedronGeometry(1,0),state.snow, state.mobile?95:180);
    bits.name="christmasImpactSnow";bits.frustumCulled=false;bits.count=0;state.root.add(bits);
    state.flakes=uniforms;state.bits=bits;state.burst=[];state.pose=new THREE.Object3D();
  }
  function snowBurst(state,x,y,z,power,kind,dir=1){
    const count=Math.min(37,Math.floor(5+power*3)),falling=kind==="board"||kind==="fir";
    for(let i=0;i<count;i++){
      const a=tau*state.random(),v=(.22+state.random()*.79)*Math.min(2.6,power*.46),sz=(falling?.023:.014)+state.random()*.036;
      if(state.burst.length>=state.bits.instanceMatrix.count)state.burst.shift();
      state.burst.push({x:x+(state.random()-.5)*(falling?.61:.045),y:y+state.random()*.026,z,
        vx:Math.cos(a)*v,vy:falling?-.24+state.random()*.59:.48+state.random()*v*.92,
        vz:falling?dir*(.11+state.random()*.59):Math.sin(a)*v,life:falling?1.22:0.65+state.random()*.26,sz});
    }
  }
  function lamps(state,wood,iron){
    const lamps=[];
    for(const x of [-8.52,8.52]){
      const z=-7.55,y=height(x,z),post=place(state.root,"christmasCourtLantern",x,y,z);
      mesh(post,new THREE.CylinderGeometry(.055,.104,5.7,8),iron,0,2.85,0).castShadow=true;
      const sign=Math.sign(x);
      tube(post,iron,[V(0,5.60,0),V(-sign*.3,5.94,0),V(-sign*.68,5.94,0),V(-sign*.80,5.67,0)],.034);
      mesh(post,new THREE.CylinderGeometry(.056,.235,.141,12),iron,-sign*.8,5.64,0);
      mesh(post,new THREE.SphereGeometry(.123,10,7),new THREE.MeshBasicMaterial({color:0xffc27f}),-sign*.8,5.56,0);
      box(post,wood,0,.13,0,.34,.24,.29);
      const warm=new THREE.SpotLight(0xffb269,68,25,1.02,.80,2);
      warm.position.set(-sign*.8,5.47,0);warm.target.position.set(-x*.63,0,6.7);
      post.add(warm,warm.target);lamps.push(warm);
    }
    return lamps;
  }

  function valleyAir(state){
    const shade={value:new THREE.Color(0x8399b0)},clock={value:0},gust={value:0};
    const mat=new THREE.ShaderMaterial({transparent:true,depthWrite:false,side:THREE.DoubleSide,
      uniforms:{shade,clock,gust},
      vertexShader:"varying vec2 p;void main(){p=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0);}",
      fragmentShader:/* glsl */`
        uniform vec3 shade;
        uniform float clock,gust;
        varying vec2 p;
        void main(){
          float spread=sin(p.x*20.+clock*.13)+.36*sin(p.x*43.-clock*.42);
          float h=.15+spread*.033;
          float edge=smoothstep(0.,.25,p.x)*smoothstep(0.,.25,1.-p.x);
          float mist=exp(-pow((p.y-h)/(.13+.041*gust),2.));
          float trails=.65+.26*sin(p.x*10.+p.y*13.-clock*.12);
          gl_FragColor=vec4(shade,mist*trails*edge*(.21+gust*.14));
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }`});
    for(const [x,z,w,y] of [[-7,-26,34,1.40],[9,-40,47,1.62],[-16,-57,61,1.73]]){
      const veil=mesh(state.root,new THREE.PlaneGeometry(w,3.9),mat,x,y,z);
      veil.name="christmasValleyMist";veil.rotation.y=.12;
    }
    state.valleyAir={shade,clock,gust};
  }
  function trailside(state){
    const wood=matte(0x4d403a),snowMat=state.snow;
    for(const [x,z,flip] of [[-16,-21,-1],[-13,-19,-1],[13.9,-24,1],[16.9,-22,1]]){
      const y=height(x,z);
      const post=place(state.root,"christmasDriftFence",x,y,z,flip*.44);
      for(const side of [-1,1]){
        const stake=box(post,wood,side*1.18,.37,0,.115,.83,.14);
        stake.rotation.z=side*.10;
        snowLump(post,snowMat,side*1.15,.81,0,.095,.048,.087,3);
      }
      for(const h of [.30,.57]){
        const rail=box(post,wood,0,h,0,2.50,.10,.13);
        rail.rotation.z=flip*.048;
        snowLump(post,snowMat,flip*.46,h+.061,.001,.65,.032,.067,2);
      }
    }
    const stones=[[-12.9,-7.1],[-14.6,-8.7],[-11.5,-.85],[11.4,-15.1],[12.2,2.4],[13.6,8.3]];
    const rock=matte(0x596776);
    for(const [i,[x,z]] of stones.entries()){
      const p=height(x,z),w=.48+state.random()*.38;
      snowLump(state.root,rock,x,p+.065,z,w,.28,.48,i);
      snowLump(state.root,snowMat,x+.07,p+.31,z-.04,w*.8,.105,.37,i+4);
    }
  }

  function sky(state){
    const colors={skyTop:{value:new THREE.Color(0x101f3b)},skyHorizon:{value:new THREE.Color(0x7c859e)},skyNight:{value:0},skyClock:{value:0},skyCloud:{value:0},skyGlow:{value:0}};
    const material=new THREE.ShaderMaterial({side:THREE.BackSide,depthWrite:false,fog:false,uniforms:colors,
      vertexShader:"varying vec3 direction; void main(){direction=position;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.0);}",
      fragmentShader:/* glsl */`
        varying vec3 direction;
        uniform vec3 skyTop,skyHorizon;
        uniform float skyNight,skyClock,skyCloud,skyGlow;
        void main(){
          vec3 d=normalize(direction);
          float h=smoothstep(-.17,.79,d.y);
          vec3 air=mix(skyHorizon,skyTop,h);
          float glow=pow(max(0.0,dot(d,normalize(vec3(-.52,.11,-.91)))),8.0)*skyGlow;
          air+=glow*vec3(.17,.087,.042)*(1.0-smoothstep(.10,.57,d.y));
          float cloud=smoothstep(.37,.82,sin(d.x*19.0+d.z*4.0+sin(d.y*38.0)*.8+skyClock*.083)*.24+sin(d.z*12.0+d.y*54.0+skyClock*.041)*.17+.46);
          air=mix(air,skyHorizon*.82,cloud*(.23+skyCloud*.51)*smoothstep(-.035,.21,d.y));
          vec3 moon=normalize(vec3(.43,.41,-.88));
          float m=max(0.0,dot(d,moon));
          air+=vec3(.17,.235,.36)*pow(m,500.0)*skyNight;
          air+=vec3(.64,.72,.85)*smoothstep(.99975,.99995,m)*skyNight*(1.-cloud*skyCloud*.94);
          gl_FragColor=vec4(air,1.);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }`});
    state.sky=mesh(state.root,new THREE.SphereGeometry(143,28,15),material);
    state.sky.frustumCulled=false;state.sky.renderOrder=-100;state.skyColors=colors;
  }

  function pawHeight(x,z){
    const yard=height(x,z);
    return Math.abs(x)<16&&z>=COURT.floorMinZ&&z<=COURT.floorMaxZ?Math.max(.011,yard):yard;
  }
  function build(placeState,supports){
    const state={root:placeState.root,mobile:placeState.mobile,random:placeState.r,snow:matte(0xc1d0dc),
      wood:matte(0x604743),iron:new THREE.MeshStandardMaterial({color:0x353d46,roughness:.56,metalness:.72}),
      time:0,day:0,marks:0,footSteps:new WeakMap(),lastShed:0,fall:0,windOffset:new THREE.Vector2(),windDirection:new THREE.Vector2(1,0)};
    placeState.christmas=state;placeState.menuOrbit=[16.4,18.8,6.5,2.4];
    sky(state);terrain(state);forest(state,state.random);
    architecture(state);trailside(state);valleyAir(state);
    court(state);hoops(state,supports);particles(state);
    AIBAChristmasWestie.load(state,()=>active()===state);
    state.lamps=lamps(state,state.wood,state.iron);
    state.lightPhases=[
      [[0x9196a9,0x364967,0xb49aa3,0xffd0a0,0xffbb7c,0xbacde7],1.15,.65,.27],
      [[0x637e9d,0x1b315a,0x7a8cae,0x929acd,0xadd1ff,0x819ecb],.68,.60,.23],
      [[0x344a69,0x081426,0x344e76,0x596e99,0x95beff,0x7e9bc7],.38,.46,.20]
    ].map(([colors,...levels])=>({colors:colors.map(hex=>new THREE.Color(hex)),levels}));
    state.stormTint=new THREE.Color(0x7390af);
    state.lightColors=state.lightPhases[0].colors.map(color=>color.clone());
    return state;
  }
  function foot(player,side,pos,heading,lift){
    const s=active();
    if(!s||!playable()||!Number.isFinite(lift))return;
    let feet=s.footSteps.get(player);
    if(!feet){feet=[{},{}];s.footSteps.set(player,feet);}
    const prev=feet[side],grounded=lift<(prev.grounded?.054:.035);
    if(grounded&&(!prev.grounded||Math.hypot(pos.x-prev.x,pos.z-prev.z)>.26)){
      trace(s,pos.x,pos.z,heading,"shoe",prev.grounded?.52:1.20,side);
      prev.x=pos.x;prev.z=pos.z;
    }
    prev.grounded=grounded;
  }
  function floor(x,z,force){
    const s=active();
    if(!s||force<.40||!Number.isFinite(x+z))return;
    trace(s,x,z,0,"ball",force);
    snowBurst(s,x,.037,z,Math.min(8,force),"floor");
  }
  function ring(level=1,kind="net",z=HOOP.z,dir=0){
    const s=active();
    if(!s)return;
    const hoop=s.hoops[Math.abs(z-COURT.farHoopZ)<3?1:0],isNet=kind==="net";
    hoop.swing=Math.min(1.5,hoop.swing*.42+level);
    hoop.kickTime=s.time;hoop.direction=dir||1;
    for(const item of hoop.bells){
      item.phase=(item.i+1)*.24+Math.random()*.81;
      item.frequency=15.8+item.i*2.3+Math.random()*3.4;
      item.resonance=.72+Math.random()*.36;
    }
    if(s.time-hoop.lastRing<(isNet?.085:.28))return;
    if(typeof playChristmasBells==="function"&&playChristmasBells(level,kind,dir))hoop.lastRing=s.time;
  }
  function hoopHit(type,event,force){
    const s=active();
    if(!s)return;
    const j=Number(force)||2.5,z=event?.z??HOOP.z,x=event?.x??HOOP.x;
    if(j<.43)return;
    const hoop=s.hoops[Math.abs(z-COURT.farHoopZ)<3?1:0],rim=type==="rim"||type==="rimMake";
    const patches=rim?hoop.frost:hoop.patches;
    let remaining=0;
    for(const p of patches){
      if(rim){
        if(Math.hypot(p.item.position.x-x,p.item.position.z-z)>.16+j*.032)continue;
      }else if(Math.abs(p.item.position.x-x)>.36+j*.09)continue;
      const lost=Math.min(p.amount,clamp(.20+j*.095,0,1));
      p.amount-=lost;remaining+=lost;
    }
    if(remaining>.08){
      snowBurst(s,x,rim?HOOP.y+.033:4.15,rim?z:hoop.panel.getWorldPosition(V(0,0,0)).z+hoop.dir*.06,
        clamp(j*.55+remaining,1.4,9),rim?"rim":"board",hoop.dir);
    }
    if(rim)ring(clamp(.13+j*.11,.18,.86),"rim",z,Math.sign(x));
    else if(j>3.1)ring(clamp(j*.06,.18,.43),"board",z,Math.sign(x));
  }
  function update(s,dt){
    const c=s.christmas;
    if(!c)return;
    c.time+=dt;
    if((playable()&&!PAUSE.on)||G.state==="menu"||G.state==="diff")c.day=Math.min(1,c.day+dt/62);
    const time=c.time,cycle=time%67;
    const front=smooth(cycle,8,23)*(1-smooth(cycle,34,50));
    const breath=(.5+.5*Math.sin(time*.73+.28*Math.sin(time*.41)))*(.5+.5*Math.sin(time*.28+1.6));
    const gust=clamp(.09+.20*breath+front*(.43+.51*breath),0,1);
    const snowRate=clamp(.21+front*.70+breath*.11,0,1);
    c.gust=gust;
    const windAngle=.27+.48*Math.sin(time*.083);
    c.windDirection.set(Math.cos(windAngle),Math.sin(windAngle));
    c.windOffset.addScaledVector(c.windDirection,dt*(.48+3.2*gust));
    c.fall+=dt*gust*.63;
    const night=smooth(c.day,.20,.89),blue=c.day<.47;
    const phase=smooth(c.day,blue?0:.47,blue?.47:1);
    const start=c.lightPhases[blue?0:1],end=c.lightPhases[blue?1:2];
    const [fog,top,horizon,warmHorizon,key,fill]=c.lightColors;
    c.lightColors.forEach((color,i)=>color.copy(start.colors[i]).lerp(end.colors[i],phase));
    fog.lerp(c.stormTint,front*.27);top.lerp(c.stormTint,front*.34);horizon.lerp(warmHorizon,(1-night)*.36*(1-front));
    scene.fog.color.copy(fog);scene.fog.near=lerp(16,7,front);scene.fog.far=lerp(119,90,night)-front*40;
    c.sky.position.copy(camera.position);c.skyColors.skyNight.value=night;
    c.skyColors.skyTop.value.copy(top);c.skyColors.skyHorizon.value.copy(horizon);
    c.skyColors.skyClock.value=time;c.skyColors.skyCloud.value=front;c.skyColors.skyGlow.value=(1-night)*(1-front*.85);
    const [keyLevel,fillLevel,ambientLevel]=start.levels.map((level,i)=>lerp(level,end.levels[i],phase));
    ambient.intensity=ambientLevel;hemi.intensity=fillLevel*(1-front*.21);
    sun.intensity=keyLevel*(1-front*.59);sun.color.copy(key);hemi.color.copy(fill);
    sun.position.set(lerp(-17,-7,night),lerp(10,19,night),lerp(6,-10,night));
    c.windowLight.intensity=lerp(4.5,12,night)+front*1.5;
    const twinkle=1+.044*Math.sin(time*1.6)+.029*Math.sin(time*4.37);
    c.treeLights.material.color.setRGB(lerp(1.63,3.31,night)*twinkle,lerp(.63,1.35,night)*twinkle,lerp(.22,.46,night));
    c.treeFill.intensity=lerp(3.6,10,night)+front*1.6;
    c.lamps.forEach(lamp=>{lamp.intensity=lerp(10,29,night)+front*10;});
    AIBAChristmasWestie.update(c,dt,pawHeight,(x,y,z)=>snowBurst(c,x,y,z,.30,"paw"),playable()&&!PAUSE.on&&!G.cutAway&&!G.battleCut);
    for(const {p,phase} of c.smoke){
      const age=(time*.134+phase)%1;
      p.position.set(1.41+.24*age+gust*.58*age*age,5.20+age*2.1,-.31+Math.sin(time+phase*10)*age*.23);
      p.scale.setScalar(.28+age*1.78);
      p.material.opacity=.64*Math.sin(Math.PI*age);
    }
    c.flakes.time.value=time;c.flakes.gust.value=gust;c.flakes.rate.value=snowRate;c.flakes.fall.value=c.fall;c.flakes.night.value=night;
    c.forestWind.value.set(time,gust);
    c.valleyAir.shade.value.copy(scene.fog.color);c.valleyAir.clock.value=time;c.valleyAir.gust.value=gust;
    document.documentElement.dataset.environmentPhase=c.day<.28?"christmasDusk":c.day<.68?"christmasBlueHour":"christmasNight";
    document.documentElement.dataset.snowWeather=front>.67?"flurry":front>.23?"snow":"light";
    if(gust>.58&&time-c.lastShed>2.7){
      c.lastShed=time;
      const x=-9.2+(c.random()-.5)*1.1;
      snowBurst(c,x,3+c.random()*1.1,-14.8-c.random()*1.25,1.5+gust,"fir",Math.sign(c.windDirection.y)||1);
    }
    c.traces.tick+=dt;
    if(c.traces.dirty&&c.traces.tick>.35){
      const {ctx,marks}=c.traces;
      ctx.save();ctx.globalCompositeOperation="destination-out";ctx.globalAlpha=.027+snowRate*.046;
      ctx.fillStyle="#000";ctx.fillRect(0,0,ctx.canvas.width,ctx.canvas.height);ctx.restore();
      marks.needsUpdate=true;c.traces.tick=0;
    }
    for(const hoop of c.hoops){
      for(const patches of [hoop.patches,hoop.frost])for(const p of patches){
        p.amount=Math.min(1,p.amount+dt*snowRate*.033);
        p.item.visible=p.amount>.055;
        p.item.scale.y=Math.max(.01,p.height*p.amount);
        p.item.position.y=p.restingY-(p.height-p.item.scale.y)*.60;
      }
      const age=time-hoop.kickTime;
      for(const {bell,a,i,phase=0,frequency=18,resonance=1} of hoop.bells){
        const amp=hoop.swing*Math.exp(-age*(1.64+i*.15));
        const swing=Math.sin(age*frequency+phase)*amp*resonance*.65+
          (.012+gust*.10)*Math.sin(time*3.6+i*1.9);
        bell.rotation.x=swing*Math.sin(a)*hoop.direction;
        bell.rotation.z=swing*Math.cos(a)*hoop.direction;
      }
    }
    let n=0;
    for(let i=c.burst.length-1;i>=0;i--){
      const p=c.burst[i];
      p.life-=dt;p.vy-=8.1*dt;p.vx+=c.windDirection.x*gust*dt*.72;p.vz+=c.windDirection.y*gust*dt*.72;p.x+=p.vx*dt;p.y+=p.vy*dt;p.z+=p.vz*dt;
      if(p.life<=0||p.y<.012){c.burst.splice(i,1);continue;}
      c.pose.position.set(p.x,p.y,p.z);c.pose.rotation.set(p.life*6,p.x*3,0);
      c.pose.scale.setScalar(p.sz*Math.min(1,p.life*3.6));c.pose.updateMatrix();
      c.bits.setMatrixAt(n++,c.pose.matrix);
    }
    c.bits.count=n;if(n)c.bits.instanceMatrix.needsUpdate=true;
  }
  function reset(placeState){
    const s=placeState?.christmas;
    if(!s)return false;
    AIBAChristmasWestie.reset(s.dog);
    s.time=0;s.day=0;s.fall=0;s.windOffset.set(0,0);s.marks=0;s.lastShed=0;s.footSteps=new WeakMap();s.burst.length=0;
    const {ctx,marks}=s.traces;ctx.clearRect(0,0,ctx.canvas.width,ctx.canvas.height);marks.needsUpdate=true;
    s.traces.dirty=false;s.traces.tick=0;
    for(const hoop of s.hoops){
      hoop.swing=0;hoop.kickTime=0;hoop.lastRing=-10;
      for(const p of [...hoop.patches,...hoop.frost])p.amount=1;
    }
    update(placeState,0);
    return true;
  }
  global.AIBAChristmasCourt=Object.freeze({build,update,reset,foot,floor,ring,hoopHit,syncBalls,displayBall});
})(window);
