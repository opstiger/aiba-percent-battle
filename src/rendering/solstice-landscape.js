/* An isolated Three r187 study of Solstice's geometric vegetation and atmospheric depth.
   Reference: https://github.com/SamG-Coder/solstice#trees-and-grass (MIT).
   Fir proportions follow the published species preset, scaled to the castle's highlands. */
(function(global){
  "use strict";
  const enabled=new URLSearchParams(location.search).get("solstice")==="1";
  const tau=Math.PI*2, goldenAngle=Math.PI*(3-Math.sqrt(5));
  const V=(x,y,z)=>new THREE.Vector3(x,y,z);
  function random(seed){
    return ()=>{
      seed=(Math.imul(1664525,seed)+1013904223)>>>0;
      return seed/4294967296;
    };
  }
  const grassColors=[0x556e39,0x647f43,0x526845,0x7f8c4c,0x6e8048,0x617747].map(hex=>new THREE.Color(hex).multiplyScalar(.47));
  function grass(heightAt,noise,section,mobile){
    const positions=[],normals=[];
    const r=random(162347983),blades=mobile?7:11;
    for(let i=0;i<blades;i++){
      const angle=goldenAngle*i;
      const radius=.54*Math.sqrt(r()),h=.47+.59*r();
      const root=V(Math.cos(angle)*radius,0,Math.sin(angle)*radius);
      const width=.013+.024*r(),bend=.14+.36*r();
      const face=V(Math.sin(angle),0,Math.cos(angle));
      const edge=V(face.z,0,-face.x);
      const at=(t,side)=>root.clone().addScaledVector(face,bend*t*t).addScaledVector(edge,width*(1-.32*t-.68*t*t)*side).setY(h*t);
      const along=[0,.40,.75,1];
      const add=point=>{
        positions.push(point.x,point.y,point.z);
        normals.push(-face.x*.16,.986,-face.z*.16);
      };
      for(let j=0;j<along.length-1;j++){
        const a=along[j],b=along[j+1];
        add(at(a,-1));add(at(a,1));add(at(b,-1));
        if(b<1){add(at(a,1));add(at(b,1));add(at(b,-1));}
      }
    }
    const geometry=new THREE.BufferGeometry();
    geometry.setAttribute("position",new THREE.Float32BufferAttribute(positions,3));
    geometry.setAttribute("normal",new THREE.Float32BufferAttribute(normals,3));
    const patches=[];
    const spacing=mobile?2.95:1.99;
    for(const side of [-1,1]){
      for(let col=0;col<38;col++){
        const cx=8+col*spacing*(col<23?1:1+(col-23)*.029);
        for(let cz=-section*.5;cz<section*.5;cz+=spacing){
          const x=side*(cx+(r()-.5)*spacing*.90),z=cz+r()*spacing;
          if(z>=section*.5)continue;
          const meadow=noise(x/11,z/section*29,29,73);
          const tuft=noise(x/3.7,z/section*89,89,37);
          if(r()>.35+.57*meadow+.16*tuft)continue;
          const spread=(.83+.78*tuft+.43*r())*(col>21?1.32:1);
          patches.push({
            x,z,y:heightAt(x,z)-.10,angle:r()*tau,
            tone:grassColors[Math.floor(r()*grassColors.length)],
            sx:spread,sy:.37+.39*meadow+.31*r(),sz:spread*(.78+.31*r())
          });
        }
      }
    }
    return {geometry,patches};
  }
  function treeGeometry(fir,lod,seed){
    const r=random(seed),pos=[],colors=[],leafMask=[];
    const bark=new THREE.Color(fir?0x594c40:0x5c5044).multiplyScalar(.62);
    const palette=(fir?[0x3d6649,0x436849,0x486d4d,0x57774b,0x537448]:
      [0x526f37,0x5d7e40,0x608143,0x688b47,0x728f48,0x7d9350]).map(hex=>new THREE.Color(hex).multiplyScalar(.42));
    function triangle(a,b,c,color,leaf){
      for(const p of [a,b,c]){
        pos.push(p.x,p.y,p.z);
        colors.push(color.r,color.g,color.b);
        leafMask.push(leaf);
      }
    }
    function branch(a,b,start,end){
      const direction=b.clone().sub(a).normalize();
      const tangent=V(0,0,1).cross(direction).normalize();
      if(tangent.lengthSq()<.001)tangent.set(1,0,0);
      const bitangent=direction.clone().cross(tangent);
      const sides=lod?5:7;
      for(let i=0;i<sides;i++){
        const ring=angle=>tangent.clone().multiplyScalar(Math.cos(angle)).addScaledVector(bitangent,Math.sin(angle));
        const left=ring(i/sides*tau),right=ring((i+1)/sides*tau);
        const p=a.clone().addScaledVector(left,start),q=a.clone().addScaledVector(right,start);
        const u=b.clone().addScaledVector(left,end),v=b.clone().addScaledVector(right,end);
        const tint=bark.clone().multiplyScalar(.75+r()*.30);
        triangle(p,q,v,tint,0);triangle(p,v,u,tint,0);
      }
    }
    function shoot(center,direction,xRadius,zRadius,depth,count){
      for(let i=0;i<count;i++){
        const angle=r()*tau,radius=Math.sqrt(r());
        const p=center.clone().add(V(Math.cos(angle)*radius*xRadius,(r()-.47)*depth,Math.sin(angle)*radius*zRadius));
        const heading=r()*tau;
        const spread=(fir?.020:.028)*(lod?1.63:1)*(.62+r()*.88);
        const x=V(Math.cos(heading),fir?.06:(r()-.5)*1.55,Math.sin(heading));
        const z=V(-x.z,.15+(r()-.5)*1.28,x.x);
        const a=p.clone().addScaledVector(x,spread),b=p.clone().addScaledVector(z,spread*.45);
        const c=p.clone().addScaledVector(x,-spread),d=p.clone().addScaledVector(z,-spread*.44);
        const shin=p.clone().addScaledVector(direction,spread*.13);shin.y+=spread*.16;
        const lightByHeight=.73+p.y*.32;
        const tint=palette[Math.floor(r()*palette.length)].clone().multiplyScalar(lightByHeight*(.78+r()*.43));
        triangle(a,b,shin,tint,1);triangle(b,c,shin,tint,1);
        triangle(c,d,shin,tint,1);triangle(d,a,shin,tint,1);
      }
    }
    const lean=(r()-.5)*(fir?.047:.22);
    const trunk=f=>V(lean*f*f+.023*Math.sin(f*5.1),f,-.064*f*f+.016*Math.sin(f*7.0));
    for(let i=0;i<7;i++){
      const a=i/7,b=(i+1)/7,rad=f=>(fir?.018:.035)*Math.pow(1-f,.83)+.0018;
      branch(trunk(a),trunk(b),rad(a)+(i===0?.014:0),rad(b));
    }
    const count=fir?(lod?27:49):(lod?16:24);
    for(let i=0;i<count;i++){
      const t=i/count;
      const f=fir?.20+.76*t:.24+.70*t;
      const phi=fir?Math.floor(i/5)*goldenAngle+(i%5)*tau/5+(r()-.5)*.25:i*goldenAngle+(r()-.5)*.55;
      const out=V(Math.cos(phi),0,Math.sin(phi));
      const across=V(-out.z,0,out.x);
      const base=trunk(f);
      const radius=fir?(.215*(1-t)+.021)*(.79+r()*.39):(.14+.21*Math.sin(Math.PI*(.15+t*.86)))*(.68+r()*.41);
      const elbow=base.clone().addScaledVector(out,radius*.53);elbow.y+=fir?.012:radius*.58;
      const tip=base.clone().addScaledVector(out,radius);tip.y+=fir?-.032*(1-t):radius*.99;
      const width=(fir?.008:.013)*(1-t*.66);
      branch(base,elbow,width,width*.58);
      branch(elbow,tip,width*.58,width*.13);
      const divisions=fir?4:5;
      for(let j=0;j<divisions;j++){
        const side=j%2?-1:1,along=.44+.59*j/(divisions-1);
        const joint=elbow.clone().lerp(tip,along);
        const twig=joint.clone().addScaledVector(across,side*radius*(.13+r()*.33));
        twig.addScaledVector(out,radius*.14);twig.y+=fir?.012:radius*(.12+r()*.28);
        if(!lod)branch(joint,twig,width*.34,.001);
        const span=radius*(fir?.31:.32)+.014;
        shoot(twig,out,span,span*(fir?.8:1.15),span*(fir?.48:1.38),fir?(lod?7:15):(lod?14:38));
      }
    }
    if(!fir){
      for(let j=0;j<6;j++){
        const phi=goldenAngle*j;
        const tip=V(Math.cos(phi)*(.08+r()*.09),1.01-r()*.08,Math.sin(phi)*.16);
        branch(trunk(.69),tip,.010,.001);
        shoot(tip,V(0,1,0),.074,.085,.13,lod?12:33);
      }
    }
    const geometry=new THREE.BufferGeometry();
    geometry.setAttribute("position",new THREE.Float32BufferAttribute(pos,3));
    geometry.setAttribute("color",new THREE.Float32BufferAttribute(colors,3));
    geometry.setAttribute("solsticeLeaf",new THREE.Float32BufferAttribute(leafMask,1));
    geometry.computeVertexNormals();
    return geometry;
  }
  function trees(s,seedPlacements,heightAt,shared,atmosphere,section){
    const r=random(61833701),groups=[[],[],[],[]];
    for(const [i,original] of seedPlacements.entries()){
      const fir=i%5===1||i%7===0;
      const count=i%6===0?3:1;
      for(let j=0;j<count;j++){
        const x=original.x+(j?(r()-.5)*13:0),z=original.z+(j?(r()-.5)*11:0);
        const crown=original.h*(fir?1.37:1.18)+2.2+(j?-.5:r()*1.45);
        groups[(fir?2:0)+(s.mobile||Math.abs(x)>81?1:0)].push({x,z,y:heightAt(x,z)-.35,
          scale:crown,yaw:r()*tau,spread:.83+r()*.34});
      }
    }
    shared.groveShade.value=groveFootprint(groups,section);
    const mat=new THREE.MeshLambertMaterial({vertexColors:true,side:THREE.DoubleSide});
    mat.onBeforeCompile=shader=>{
      shader.uniforms.passingCloud={value:s.passingCloud};
      shader.uniforms.giantBirdShadow=shared.giantBirdShadow;
      shader.uniforms.seasonTint=shared.seasonTint;
      shader.uniforms.snowCover=shared.snowCover;
      shader.uniforms.pastureClock=shared.clock;
      shader.uniforms.pastureTravel=shared.travel;
      shader.uniforms.sunDirection={value:sun.position};
      shader.vertexShader=`attribute float solsticeLeaf;varying vec3 groveWorld;varying float leaf;uniform float pastureClock;
        ${AIBAMeadowWeather.windGLSL}\n`+shader.vertexShader.replace("#include <begin_vertex>",`
        #include <begin_vertex>
        vec2 anchor=(modelMatrix*instanceMatrix[3]).xz;
        vec3 wind=sampleMeadowWind(anchor,pastureClock,.64);
        transformed.xz+=meadowLocalWind(instanceMatrix,MEADOW_WIND_DIR*wind.x+MEADOW_WIND_PERP*wind.y)*position.y*position.y*(.028+.016*solsticeLeaf);
        groveWorld=(modelMatrix*instanceMatrix*vec4(transformed,1.0)).xyz;
        leaf=solsticeLeaf;
      `);
      shader.fragmentShader=`varying vec3 groveWorld;varying float leaf;
        uniform vec3 seasonTint,sunDirection;uniform float pastureClock,pastureTravel,snowCover;
        ${atmosphere}\n`+shader.fragmentShader.replace("#include <color_fragment>",`
        #include <color_fragment>
        float shade=sampleCloudShadow(groveWorld.xz-vec2(0.0,pastureTravel),pastureClock);
        float back=pow(max(0.0,dot(normalize(groveWorld-cameraPosition),normalize(sunDirection))),2.4);
        diffuseColor.rgb*=mix(vec3(1.0),seasonTint,.62);
        diffuseColor.rgb=mix(diffuseColor.rgb,vec3(.55,.62,.64),snowCover*leaf*.43);
        diffuseColor.rgb+=vec3(.022,.029,.008)*back*leaf*(1.0-shade*.77);
        diffuseColor.rgb*=mix(vec3(1.0),vec3(.53,.69,.77),shade*.84);
      `).replace("#include <fog_fragment>",`
        #ifdef USE_FOG
          float groveFog=smoothstep(10.,465.,vFogDepth);
          gl_FragColor.rgb=mix(gl_FragColor.rgb,fogColor,groveFog*.92);
        #endif
      `);
    };
    mat.customProgramCacheKey=()=>"solsticeGrove";
    const templates=groups.map((list,i)=>list.length?treeGeometry(i>1,i%2,4629+i*127):null);
    return parent=>{
      for(const [i,list] of groups.entries()){
        if(!list.length)continue;
        const grove=new THREE.InstancedMesh(templates[i],mat,list.length),pose=new THREE.Object3D();
        grove.name=i>1?"solsticeFirWhorls":"solsticeOakGrove";
        for(const [index,tree] of list.entries()){
          pose.position.set(tree.x,tree.y,tree.z);pose.rotation.y=tree.yaw;
          pose.scale.set(tree.scale*tree.spread,tree.scale,tree.scale*tree.spread);
          pose.updateMatrix();grove.setMatrixAt(index,pose.matrix);
        }
        grove.instanceMatrix.needsUpdate=true;
        parent.add(grove);
      }
    };
  }
  function groveFootprint(groups,section){
    const canvas=document.createElement("canvas");
    canvas.width=384;canvas.height=384;
    const ctx=canvas.getContext("2d");
    for(const trees of groups){
      for(const {x,z,scale,spread} of trees){
        const radius=scale*spread*.40;
        ctx.save();
        ctx.translate(canvas.width*(.5+x/364),canvas.height*(.5-z/section));
        ctx.scale(canvas.width*radius/364,canvas.height*radius/section);
        const stamp=ctx.createRadialGradient(0,0,0,0,0,1);
        stamp.addColorStop(0,"rgba(0,0,0,.63)");
        stamp.addColorStop(.49,"rgba(0,0,0,.45)");
        stamp.addColorStop(1,"rgba(0,0,0,0)");
        ctx.fillStyle=stamp;ctx.fillRect(-1,-1,2,2);ctx.restore();
      }
    }
    const texture=new THREE.CanvasTexture(canvas);
    texture.wrapT=THREE.RepeatWrapping;
    return texture;
  }
  function shadeGround(mat,shared,section){
    const compile=mat.onBeforeCompile;
    const key=mat.customProgramCacheKey();
    mat.customProgramCacheKey=()=>key+"-grove-shade";
    mat.onBeforeCompile=shader=>{
      compile(shader);
      shader.uniforms.groveShade=shared.groveShade;
      shader.uniforms.groveSun={value:sun.position};
      shader.fragmentShader=`uniform sampler2D groveShade;uniform vec3 groveSun;
`+
        shader.fragmentShader.replace(/(vec2 groundXZ=[^;]+;)/,`$1
        vec2 shift=groveSun.xz/max(18.0,groveSun.y)*4.9;
        vec2 packing=vec2(364.0,${section.toFixed(1)});
        float underGrove=texture2D(groveShade,(groundXZ+shift)/packing+.5).a;
        float underRoots=texture2D(groveShade,groundXZ/packing+.5).a;
        diffuseColor.rgb*=1.0-min(.55,underGrove*.69+underRoots*.26);
      `);
    };
  }
  function applyAir(air,mobile){
    const mat=air.airMaterial;
    air.solstice=true;
    mat.fragmentShader=`
      varying vec2 vUv;
      uniform sampler2D sceneDepth;
      uniform mat4 invProjection,cameraWorld;
      uniform vec3 uFogColor,uSunDir;
      uniform float uAirDensity,uGoldGlow,uTime;
      float grain(vec2 p){
        p=fract(p*vec2(123.34,456.21));
        p+=dot(p,p+45.32);return fract(p.x*p.y);
      }
      float noise(vec2 p){
        vec2 i=floor(p),f=fract(p);f=f*f*(3.0-2.0*f);
        return mix(mix(grain(i),grain(i+vec2(1,0)),f.x),
                   mix(grain(i+vec2(0,1)),grain(i+1.0),f.x),f.y);
      }
      void main(){
        float d=texture2D(sceneDepth,vUv).r;
        vec4 v=invProjection*vec4(vUv*2.0-1.0,d*2.0-1.0,1.0);
        vec3 viewP=v.xyz/max(v.w,1e-5);
        vec3 ray=normalize((cameraWorld*vec4(viewP,0.0)).xyz);
        float limit=min(length(viewP),530.0);
        vec3 sunDir=normalize(uSunDir);
        float forward=pow(max(0.0,dot(ray,sunDir)),7.0);
        vec3 warm=mix(vec3(.83,.87,.83),vec3(1.00,.77,.54),uGoldGlow*.86);
        vec3 light=mix(uFogColor,warm,.20+forward*.50);
        float extent=0.0;
        // Skip the empty space above the ground fog before tracing along the visible ray.
        float entry=0.0,exit=limit;
        if(abs(ray.y)>.001){
          float a=(-87.0-cameraPosition.y)/ray.y,b=(-45.0-cameraPosition.y)/ray.y;
          entry=max(0.0,min(a,b));exit=min(limit,max(a,b));
        }else if(cameraPosition.y>-45.0||cameraPosition.y< -87.0){
          exit=0.0;
        }
        float fogLength=max(0.0,exit-entry);
        if(fogLength>0.0){
          float ds=fogLength/${mobile?"6.0":"11.0"};
          for(int i=0;i<${mobile?6:11};i++){
            float distance=entry+(float(i)+.5)*ds;
            vec3 at=cameraPosition+ray*distance;
            vec2 p=at.xz-vec2(.70,-.29)*uTime;
            float bank=noise(p*vec2(.014,.021));
            float wisps=noise(p*vec2(.043,.067)+vec2(bank*1.7,0));
            float top=mix(-66.0,-46.0,smoothstep(.31,.82,bank));
            float core=(1.0-smoothstep(top-10.0,top,at.y))*smoothstep(-85.5,-72.5,at.y);
            float edge=smoothstep(.32,.87,bank*.75+wisps*.25);
            float slope=mix(.72,1.0,smoothstep(6.0,96.0,abs(at.x)));
            extent+=core*edge*slope*ds;
          }
        }
        float heightFade=.38+.62*(1.0-smoothstep(-68.0,4.0,cameraPosition.y));
        float airDepth=1.0-exp(-limit*.00047*heightFade);
        float pockets=1.0-exp(-extent*(.023+uAirDensity*.108));
        float a=clamp(airDepth+pockets*.68,0.0,.68);
        // AIBAGrade blends straight RGB by the stored alpha.
        gl_FragColor=vec4(light,a);
      }`;
    return air;
  }
  global.AIBASolsticeLandscape=Object.freeze({enabled,grass,trees,applyAir,shadeGround});
})(window);
