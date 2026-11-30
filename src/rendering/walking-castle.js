/* Castle geometry stays in court space. The scenery advances past it at the speed of its planted feet. */
(function(global){
  "use strict";

  const lowerDeck=-34,groundY=lowerDeck-41.2,section=320,stepTime=3.58,stance=.74,stride=5.1;
  const roofBounds=Object.freeze({half:9.62,low:-12.35,high:21.73});
  const travelSpeed=stride/(stepTime*stance);
  const tau=2*Math.PI;
  const iron=0x28383d,soot=0x392e32,copper=0xb56244,brass=0xd9ab60,patina=0x4c8281;
  const wood=0x694738,plaster=0xe2bb83,gold=0xffce76,cream=0xf3deaa;
  const axisY=new THREE.Vector3(0,1,0);
  const wrap=(v,m)=>((v%m)+m)%m;
  const smooth=THREE.MathUtils.smoothstep;

  function mesh(parent,geo,mat,name){
    const object=new THREE.Mesh(geo,mat);object.name=name;parent.add(object);return object;
  }
  function heightAt(x,z){
    const a=z/section*tau;
    const bank=smooth(Math.abs(x),22,56);
    return groundY+bank*(2+2.6*Math.sin(x*.081+a*2)+1.9*Math.cos(x*.052-a*3)+4.7*Math.cos(x*.029-a));
  }
  function linear(hex){return new THREE.Color(hex).convertSRGBToLinear();}
  function makeTerrain(s,kit){
    const {root,mobile,r}=s;
    const width=760,nx=mobile?76:112,nz=mobile?48:72;
    const g=new THREE.PlaneGeometry(width,section,nx,nz);g.rotateX(-Math.PI/2);
    const p=g.attributes.position,uv=g.attributes.uv,col=new Float32Array(p.count*3);
    const c=new THREE.Color(),fern=linear(0x557335),ochre=linear(0xbec36e),grass=linear(0x879a48),moss=linear(0x5f903f);
    for(let i=0;i<p.count;i++){
      const x=p.getX(i),z=p.getZ(i),a=z/section*tau;
      const folds=.5+.5*Math.sin(a*5+x*.095+1.6*Math.sin(a*3-x*.026));
      const sunPatch=.5+.5*Math.cos(x*.045-a*3+Math.sin(a*2)*1.8);
      const path=1-smooth(Math.abs(x-11-3*Math.sin(a*2)),.75,3.2);
      c.copy(fern).lerp(grass,folds).lerp(moss,sunPatch*.54).lerp(ochre,path*.74+sunPatch*.11);
      col.set([c.r,c.g,c.b],i*3);p.setY(i,heightAt(x,z));
      uv.setXY(i,x*.16,z*.1625);
    }
    g.setAttribute("color",new THREE.BufferAttribute(col,3));g.computeVertexNormals();
    // Repair the central-difference normal at the two edges of the cyclic strip.
    const norm=g.attributes.normal;
    for(let row of [0,nz])for(let i=0;i<=nx;i++){
      const j=row*(nx+1)+i,x=p.getX(j),z=p.getZ(j);
      const n=new THREE.Vector3(heightAt(x-.2,z)-heightAt(x+.2,z),.4,heightAt(x,z-.2)-heightAt(x,z+.2)).normalize();
      norm.setXYZ(j,n.x,n.y,n.z);
    }
    const tex=new THREE.TextureLoader().load("assets/meadow/leafy-grass.jpg");
    tex.wrapS=tex.wrapT=THREE.RepeatWrapping;tex.encoding=THREE.sRGBEncoding;
    tex.anisotropy=Math.min(4,renderer.capabilities.getMaxAnisotropy());
    const mat=new THREE.MeshLambertMaterial({vertexColors:true,map:tex,color:0x98aba5});
    mat.onBeforeCompile=shader=>{
      shader.vertexShader="varying vec2 castleMeadowWorld;\n"+shader.vertexShader.replace("#include <begin_vertex>",
        "#include <begin_vertex>\n castleMeadowWorld=(modelMatrix*vec4(transformed,1.0)).xz;");
      shader.fragmentShader="varying vec2 castleMeadowWorld;\n"+shader.fragmentShader.replace("#include <map_fragment>",`
        vec3 turf=mapTexelToLinear(texture2D(map,vUv)).rgb;
        vec2 shape=(castleMeadowWorld-vec2(4.5,4.0))/vec2(28.0,34.5);
        float canopy=.5+.5*sin(castleMeadowWorld.x*.061+sin(castleMeadowWorld.y*.056)*1.4)*cos(castleMeadowWorld.y*.075);
        diffuseColor.rgb*=mix(vec3(.64,.81,.83),vec3(.98,.94,.77),canopy);
        float hullShadow=(1.0-smoothstep(.32,1.34,length(shape)))*.60;
        diffuseColor.rgb*=mix(vec3(1.02),vec3(.47)+turf*1.2,.66)*(1.0-hullShadow);
      `);
    };
    const meadowShader=mat.onBeforeCompile;
    mat.onBeforeCompile=shader=>{
      meadowShader(shader);
      shader.fragmentShader=shader.fragmentShader.replace("#include <fog_fragment>",`
        #ifdef USE_FOG
          float distanceFade=smoothstep(105.0,415.0,fogDepth);
          gl_FragColor.rgb=mix(gl_FragColor.rgb,vec3(.39,.49,.38),distanceFade*.90);
        #endif
      `);
    };
    mat.customProgramCacheKey=()=>"castleMeadowV3";
    const decor=kit.batch();
    const petals=[0xe9d3f2,0xf2d778,0xeb9685,0x9795cc,0xffedc8],stem=0x728449;
    for(let i=0;i<(mobile?510:920);i++){
      const z=(r()-.5)*section,x=(i%2?1:-1)*(6+Math.pow(r(),1.8)*91);
      const y=heightAt(x,z),h=.15+r()*.36;
      decor.box(stem,x,y+h*.43,z,.035,h,.035,0,0,.11+r()*.36);
      decor.add(kit.petal,petals[i%petals.length],x-h*.16,y+h*.93,z,.11+r()*.11,.046,.11+r()*.1);
    }
    for(const [px,pz,color] of [[-26,-48,0xb9a5d8],[28,-34,0xf2d778],[-37,53,0xe7b0c5],[42,95,0xfaf0cb],[-31,-104,0xdba982],[30,9,0xaaa0d5]]){
      for(let i=0;i<(mobile?42:83);i++){
        const a=r()*tau,spread=Math.sqrt(r()),x=px+Math.cos(a)*spread*6.9,z=pz+Math.sin(a)*spread*11.8;
        const y=heightAt(x,z),h=.35+r()*.37;
        decor.box(stem,x,y+h*.44,z,.048,h,.048,0,0,r()*.3);
        decor.add(kit.petal,i%4?color:0xf5e5aa,x,y+h*.94,z,.19+r()*.11,.08,.20+r()*.14);
      }
    }
    for(let grove=0;grove<18;grove++){
      const sign=grove%2?1:-1,cx=sign*(26+r()*100),cz=(r()-.5)*278;
      const count=grove%3===0?5:2;
      for(let j=0;j<count;j++){
        const x=cx+(r()-.5)*9,z=cz+(r()-.5)*13,y=heightAt(x,z),h=2.6+r()*4;
        decor.add(kit.cylinder,wood,x,y+h*.36,z,h*.10,h*.72,h*.10,0,0,.12*(r()-.5));
        for(let k=0;k<4;k++){
          const a=k*2.37,hk=h*(k===3?.99:.76)+r()*.8;
          decor.add("blob",[0x79945a,0x52764a,0x91a263,0x63834f][k],x+Math.cos(a)*h*.23,y+hk,z+Math.sin(a)*h*.22,h*.39,h*.37,h*.36,0,r()*tau,0);
        }
      }
    }
    for(let i=0;i<38;i++){
      const x=(i%2?1:-1)*(20+r()*80),z=(r()-.5)*307,y=heightAt(x,z),h=.4+r()*1.3;
      decor.add("rock",[0x918d7e,0xa29c86,0x787e75][i%3],x,y+h*.12,z,h*1.8,h,h*1.09,0,r()*tau,r()*.4);
    }
    for(const [x,z] of [[52,-94],[-58,42],[76,105]]){
      for(let i=0;i<4;i++){
        const px=x+(r()-.5)*13,pz=z+(r()-.5)*12,y=heightAt(px,pz);
        decor.box(0xe4d1a4,px,y+1.25,pz,3.6,2.6,4.2,0,i*.18,0);
        decor.add(kit.gable,i%2?0xa1664d:0x764f49,px,y+2.5,pz,4.05,1.3,4.6,0,i*.18,0);
        decor.box(0x534b44,px-.9,y+3.35,pz-.4,.3,1.5,.38);
      }
    }
    const detailsRoot=new THREE.Group();
    const details=decor.finish(detailsRoot,"pastureFlowersTreesAndHamlets");
    return [-1,0,1].map(i=>{
      const tile=new THREE.Group();tile.name="movingMeadowSection";root.add(tile);
      mesh(tile,g,mat,"meadowGrassTerrain");
      if(details)mesh(tile,details.geometry,details.material,details.name);
      return {tile,origin:section*i};
    });
  }
  function cloudTexture(r){
    const canvas=document.createElement("canvas");canvas.width=256;canvas.height=128;
    const ctx=canvas.getContext("2d");
    // Soft, painted edges with a blue-grey underside and a cream sunlit crest.
    for(let pass=0;pass<2;pass++){
      for(let i=0;i<30;i++){
        const f=r(),x=39+f*178,y=pass?43+r()*27:65+r()*24,shape=Math.sin(f*Math.PI);
        const rad=12+r()*15+shape*18;
        ctx.save();ctx.translate(x,y);ctx.scale(1.16,.78);
        const grad=ctx.createRadialGradient(-3,-5,1,0,0,rad);
        grad.addColorStop(0,pass?"rgba(255,248,224,.54)":"rgba(166,189,211,.44)");
        grad.addColorStop(.53,pass?"rgba(255,245,223,.28)":"rgba(181,195,215,.25)");
        grad.addColorStop(1,"rgba(223,233,242,0)");
        ctx.fillStyle=grad;ctx.fillRect(-rad,-rad,rad*2,rad*2);ctx.restore();
      }
    }
    const texture=new THREE.CanvasTexture(canvas);texture.encoding=THREE.sRGBEncoding;return texture;
  }
  function atmosphere(s){
    const panorama=new THREE.TextureLoader().load("assets/castle/highland-horizon.webp");
    panorama.anisotropy=Math.min(4,renderer.capabilities.getMaxAnisotropy());
    const skyMat=new THREE.ShaderMaterial({
      uniforms:{landscape:{value:panorama}},side:THREE.BackSide,depthWrite:false,
      vertexShader:`varying vec3 dir;void main(){
        dir=position;
        vec4 clip=projectionMatrix*vec4(mat3(viewMatrix)*position,1.);
        gl_Position=clip.xyww;
      }`,
      fragmentShader:`varying vec3 dir;uniform sampler2D landscape;
        void main(){vec3 ray=normalize(dir);
          float h=clamp(.19+1.27*asin(ray.y),.012,.995);
          float az=atan(ray.x,ray.z)/6.2831853+.5;
          vec3 colour=texture2D(landscape,vec2(.003+.994*(1.-abs(mod(az*2.+.37,2.)-1.)),h)).rgb;
          colour=mix(colour,vec3(.20,.40,.65),smoothstep(.62,.95,ray.y));gl_FragColor=vec4(colour,1.);}`
    });
    skyMat.map=panorama;
    const shell=mesh(s.root,new THREE.SphereGeometry(1,48,32),skyMat,"castleHighlandSky");
    shell.frustumCulled=false;shell.renderOrder=-990;
    return cloudTexture(s.r);
  }
  function primitives(batch){
    const shape=new THREE.Shape();shape.moveTo(-.5,-.5);shape.lineTo(.5,-.5);shape.lineTo(.5,.16);shape.quadraticCurveTo(.5,.53,0,.53);shape.quadraticCurveTo(-.5,.53,-.5,.16);shape.closePath();
    const gable=new THREE.Shape();gable.moveTo(-.5,0);gable.lineTo(.5,0);gable.lineTo(0,1);gable.closePath();
    const extrude=shape=>new THREE.ExtrudeGeometry(shape,{depth:1,bevelEnabled:false,curveSegments:6}).translate(0,0,-.5);
    const cylinder=new THREE.CylinderGeometry(.5,.5,1,14).toNonIndexed();
    const cone=new THREE.CylinderGeometry(.025,.5,1,14).toNonIndexed();
    const arch=extrude(shape),roof=extrude(gable),petal=new THREE.OctahedronGeometry(1);
    return {batch,cylinder,cone,arch,gable:roof,petal,dispose(){[cylinder,cone,arch,roof,petal].forEach(g=>g.dispose());}};
  }
  function builder(kit){
    const b=kit.batch(),up=new THREE.Vector3(0,1,0),q=new THREE.Quaternion(),e=new THREE.Euler();
    const rod=(a,c,w,color,round=false)=>{
      const d=new THREE.Vector3().subVectors(c,a),len=d.length();
      const mid=new THREE.Vector3().addVectors(a,c).multiplyScalar(.5);
      e.setFromQuaternion(q.setFromUnitVectors(up,d.normalize()));
      b.add(round?kit.cylinder:"box",color,mid.x,mid.y,mid.z,w,len,w,e.x,e.y,e.z);
    };
    const cyl=(col,x,y,z,w,h,d=w,rx=0,ry=0,rz=0)=>b.add(kit.cylinder,col,x,y,z,w,h,d,rx,ry,rz);
    return {b,rod,cyl};
  }
  const v=(x,y,z)=>new THREE.Vector3(x,y,z);
  function windowAt(b,kit,x,y,z,w,h,angle){
    const front=(d)=>[x+Math.sin(angle)*d,y,z+Math.cos(angle)*d];
    b.add(kit.arch,wood,x,y,z,w,h,.18,0,angle,0);
    b.add(kit.arch,0x523d34,...front(.108),w*.82,h*.86,.048,0,angle,0);
    b.add(kit.arch,gold,...front(.139),w*.64,h*.72,.025,0,angle,0);
    const [px,,pz]=front(.165);
    b.box(0x845b38,px,y-.025,pz,w*.64,.055,.062,0,angle,0);
    b.box(0x845b38,px,y-.028,pz,.052,h*.73,.062,0,angle,0);
    b.box(brass,x,y-h*.50,z,w*1.19,.082,.28,0,angle,0);
  }
  function house(c,kit,x,y,z,w,d,h,rise,roofColor,wall){
    const {b,rod}=c,top=y+h;
    b.box(wall,x,y+h*.5,z,w,h,d);
    b.box(wood,x,y+.14,z,w+.2,.22,d+.2);b.box(wood,x,top-.1,z,w+.21,.24,d+.22);
    b.add(kit.gable,wall,x,top,z,w,rise,d);
    const pitch=Math.atan2(rise,w*.5),slope=Math.hypot(w*.5,rise);
    for(const side of [-1,1]){
      b.box(roofColor,x+side*w*.255,top+rise*.50,z,slope+.45,.25,d+.66,0,0,-side*pitch);
      for(let step=1;step<6;step++){
        const f=step/6;
        b.box(step%2?0x884b41:0x68464a,x+side*w*.5*f,top+rise*(1-f)+.15,z,.036,.052,d+.62,0,0,-side*pitch);
      }
      for(const end of [-1,1]){
        const edge=z+end*(d*.5+.37);
        rod(v(x,top+rise+.02,edge),v(x+side*(w*.5+.29),top-.10,edge),.148,brass);
        b.box(wood,x+side*(w*.5-.08),y+h*.5,z+end*(d*.5+.012),.16,h,.13);
      }
      for(let i=0;i<3;i++){
        const pz=z+d*(i-1)*.28;
        if(i!==1||d>3.4)windowAt(b,kit,x+side*(w*.50+.05),y+h*.64,pz,Math.min(.92,d*.21),Math.min(1.46,h*.51),side*Math.PI/2);
      }
    }
    b.box(0x67433d,x,top+rise+.12,z,.19,.14,d+.77);
    for(const dir of [-1,1]){
      const face=z+dir*(d*.5+.034);
      windowAt(b,kit,x,y+h*.60,face,Math.min(1.19,w*.38),Math.min(1.8,h*.68),dir===1?0:Math.PI);
      for(const side of [-1,1]){
        rod(v(x+side*(w*.5-.17),y+.27,face),v(x+side*w*.22,y+h*.92,face),.12,wood);
      }
    }
  }
  // Inset each atlas quadrant and mirror adjacent cells so close views never sample another material.
  function weathered(material,armor=false,houseFinish=null){
    material.onBeforeCompile=shader=>{
      shader.uniforms.castleAtlas={value:material.map};
      if(houseFinish){
        shader.uniforms.plasterTint={value:linear(houseFinish.wall)};
        shader.uniforms.roofTint={value:linear(houseFinish.roof)};
        shader.uniforms.doorTint={value:linear(houseFinish.door)};
        shader.uniforms.surfaceSeed={value:houseFinish.seed};
      }
      const decl="varying vec3 cPos; varying vec3 cNormal; varying vec2 cPanel; varying vec3 cTint;\n";
      shader.vertexShader=decl+(armor?"attribute vec2 panelUv;\n":"")+shader.vertexShader.replace("#include <begin_vertex>",
        "#include <begin_vertex>\n cPos=position; cNormal=normal; cTint=color; cPanel="+(armor?"panelUv":"vec2(0.5)")+";");
      const f=houseFinish;
      const same=(rgb)=>{const c=linear(rgb);return 'distance(cTint,vec3('+[c.r,c.g,c.b].map(n=>n.toFixed(5)).join(',')+'))<0.002';};
      shader.fragmentShader=decl+`
        uniform sampler2D castleAtlas; uniform vec3 plasterTint,roofTint,doorTint; uniform float surfaceSeed;
        vec2 folded(vec2 p){return .009+.982*(1.0-abs(mod(p,2.0)-1.0));}
        vec3 surfaceSample(vec2 uv,vec2 quadrant){
          vec3 s=texture2D(castleAtlas,(folded(uv)+quadrant)*.5).rgb;
          return s*s;
        }
      `+shader.fragmentShader.replace("#include <color_fragment>",`
        #include <color_fragment>
        vec3 n=normalize(cNormal);
        vec2 side=abs(n.z)>.66?cPos.xy:vec2(cPos.z,cPos.y);
        vec2 uv=side*.135+vec2(.17,.61);
        vec3 weights=pow(abs(n),vec3(3.0)); weights/=max(.001,dot(weights,vec3(1.0)));
        vec3 pat=surfaceSample(cPos.zy*.096,vec2(0.,1.))*weights.x+
                 surfaceSample(cPos.xz*.096+.31,vec2(0.,1.))*weights.y+
                 surfaceSample(cPos.xy*.096+.17,vec2(0.,1.))*weights.z;
        float ferric=clamp(dot(pat,vec3(.70,.23,.07))*2.2,0.,1.);
        ${armor?`
          float seam=min(min(cPanel.x,1.-cPanel.x),min(cPanel.y,1.-cPanel.y));
          float run=1.-smoothstep(.012,.105,seam);
          diffuseColor.rgb=mix(cTint*(.60+1.5*ferric),pat*.67,clamp(.20+ferric*.42+run*.12,0.,.78));
          diffuseColor.rgb*=mix(.62,1.0,smoothstep(.0,.042,seam));
        `:f?`
          if(distance(cTint,plasterTint)<.002){
            diffuseColor.rgb=surfaceSample(side*.21+vec2(surfaceSeed,.13),vec2(1.,1.))*.76;
          }else if(distance(cTint,roofTint)<.002){
            diffuseColor.rgb=surfaceSample(vec2(cPos.z*.24,cPos.y*.30)+.11,vec2(1.,0.))*.82;
          }else if(${same(wood)}||${same(0x705549)}||distance(cTint,doorTint)<.002){
            diffuseColor.rgb=mix(cTint,surfaceSample(side*.38,vec2(0.,0.)),.71);
          }else{diffuseColor.rgb*=.70+.73*ferric;}
        `:`diffuseColor.rgb*=.65+.93*ferric;`}
      `).replace("#include <roughnessmap_fragment>",`#include <roughnessmap_fragment>
        roughnessFactor=clamp(roughnessFactor+.43*ferric-.18,.32,.98);`).replace("#include <metalnessmap_fragment>",`#include <metalnessmap_fragment>
        metalnessFactor*=1.0-.85*ferric;`).replace("#include <normal_fragment_maps>",`
        #include <normal_fragment_maps>
        vec3 dpX=dFdx(-vViewPosition),dpY=dFdy(-vViewPosition);
        vec3 axisX=cross(dpY,normal),axisY=cross(normal,dpX);
        float det=dot(dpX,axisX);
        float relief=dot(diffuseColor.rgb,vec3(.31,.54,.15));
        normal=normalize(abs(det)*normal-sign(det)*.065*(dFdx(relief)*axisX+dFdy(relief)*axisY)+normal*.000001);
      `);
    };
    material.customProgramCacheKey=()=>armor?"castlePlateV3":houseFinish?"castleDwelling":"castleFittingsV3";
    return material;
  }
  function finishSurface(s,object,armor=false,home=null){
    const previous=object.material;
    const mat=new THREE.MeshStandardMaterial({vertexColors:true,side:previous.side,roughness:home ? .88 : .74,metalness:home ? .05 : .33});
    if(s.reflection){mat.envMap=s.reflection;mat.envMapIntensity=home ? .004 : .020;mat.userData.castleReflection=mat.envMapIntensity;}
    // The venue's disposal walk owns material textures through standard material slots.
    mat.map=s.atlas;
    weathered(mat,armor,home);
    const patch=mat.onBeforeCompile;
    mat.onBeforeCompile=shader=>{patch(shader);shader.fragmentShader=shader.fragmentShader.replace("#include <map_fragment>","");};
    object.material=mat;previous.dispose();object.castShadow=true;object.receiveShadow=true;
  }
  function armoredBulb(s,c,kit,body){
    const {x,y,z,rx,ry,rz,palette,rows=7,columns=12,seed=0}=body;
    const color=[],positions=[],normals=[],panelUv=[];
    const shades=palette.map(linear);
    function point(e,a,offset=0){
      const bulge=1+.062*Math.sin(a*3+.63+seed)*Math.cos(e)+.035*Math.sin(a*5+e*4+seed);
      const nx=Math.cos(e)*Math.sin(a),ny=Math.sin(e),nz=-Math.cos(e)*Math.cos(a);
      const norm=v(nx/rx,ny/ry,nz/rz).normalize();
      return {pos:v(x+nx*rx*bulge+Math.sin(e)*.95,y+ny*ry,z+nz*rz*bulge).addScaledVector(norm,offset),norm};
    }
    const backingGeo=new THREE.SphereGeometry(1,32,20);
    const verts=backingGeo.attributes.position;
    for(let i=0;i<verts.count;i++){
      const vx=verts.getX(i),vy=verts.getY(i),vz=verts.getZ(i),a=Math.atan2(vx,-vz),e=Math.asin(Math.min(1,Math.max(-1,vy)));
      const p=point(e,a,-.50).pos;verts.setXYZ(i,p.x,p.y,p.z);
    }
    backingGeo.computeVertexNormals();
    const core=mesh(s.root,backingGeo,new THREE.MeshStandardMaterial({color:0x302c2b,roughness:.91}),"boilerSeams");
    core.receiveShadow=true;
    const add=(q,shade)=>{
      positions.push(q.pos.x,q.pos.y,q.pos.z);normals.push(q.norm.x,q.norm.y,q.norm.z);
      color.push(shade.r,shade.g,shade.b);panelUv.push(q.u,q.w);
    };
    for(let row=0;row<rows;row++)for(let k=0;k<columns;k++){
      const step=tau/columns,base=(k+(row%2)*.35)*step+.07*seed;
      const e0=-Math.PI/2+row*Math.PI/rows,e1=e0+Math.PI/rows;
      const a0=base+.0055,a1=base+step-.0055,shade=shades[(k*3+row+Math.floor(s.r()*shades.length))%shades.length].clone();
      shade.multiplyScalar(.68+s.r()*.25);
      const low=e0+.006,high=e1-.006,bead=.055+s.r()*.065;
      const jag=.017*Math.sin(k*12.1+row*7.3);
      const patch=(u,w)=>({...point(low+(high-low)*w,a0+(a1-a0)*u+jag*Math.sin(w*Math.PI),bead),u,w});
      const tessellation=s.mobile?3:(rx>12?5:4);
      for(let j=0;j<tessellation;j++)for(let i=0;i<tessellation;i++){
        const q0=patch(i/tessellation,j/tessellation),q1=patch((i+1)/tessellation,j/tessellation);
        const q2=patch(i/tessellation,(j+1)/tessellation),q3=patch((i+1)/tessellation,(j+1)/tessellation);
        for(const q of [q0,q2,q1,q1,q2,q3])add(q,shade);
      }
      const size=Math.min(.155,rx*.016+.035);
      for(const u of [.12,.42,.75,.94]){
        const {pos}=patch(u,.13);c.b.add(kit.petal,0x695f53,pos.x,pos.y,pos.z,size,size,size);
      }
    }
    const geom=new THREE.BufferGeometry();
    geom.setAttribute("position",new THREE.Float32BufferAttribute(positions,3));
    geom.setAttribute("normal",new THREE.Float32BufferAttribute(normals,3));
    geom.setAttribute("color",new THREE.Float32BufferAttribute(color,3));
    geom.setAttribute("panelUv",new THREE.Float32BufferAttribute(panelUv,2));
    const mat=new THREE.MeshStandardMaterial();
    const shell=mesh(s.root,geom,mat,"rivetedBoilerArmor");finishSurface(s,shell,true);
  }
  function duct(c,kit,points,radius,col, collars=true){
    const path=new THREE.CatmullRomCurve3(points);
    const tube=new THREE.TubeGeometry(path,Math.max(12,points.length*6),radius,10,false).toNonIndexed();
    c.b.add(tube,col,0,0,0,1,1,1);tube.dispose();
    if(collars)for(const k of [.035,.20,.40,.66,.91,.97]){
      const p=path.getPointAt(k),dir=path.getTangentAt(k).multiplyScalar(Math.min(.24,radius*.35));
      c.rod(p.clone().sub(dir),p.clone().add(dir),radius*2.20,k>.92?copper:0x927f67,true);
    }
  }
  function porthole(c,kit,p,d,diam,glass){
    const {b,rod}=c;
    const at=t=>p.clone().addScaledVector(d,t);
    rod(at(-.46),at(.21),diam*1.12,soot,true);
    rod(at(.20),at(.34),diam*1.03,0x695345,true);
    rod(at(.34),at(.43),diam*.9,0x878574,true);
    rod(at(.422),at(.448),diam*.77,0x343b39,true);
    rod(at(.448),at(.46),diam*.55,glass,true);
    const u=v(d.z,0,-d.x);
    for(let i=0;i<8;i++){
      const a=i*tau/8,pt=at(.465).addScaledVector(u,diam*.442*Math.cos(a));pt.y+=diam*.442*Math.sin(a);
      b.add(kit.petal,0x695f50,pt.x,pt.y,pt.z,.043*diam,.040*diam,.047*diam);
    }
    if(glass!==0x252728){
      const spot=at(.475).addScaledVector(u,diam*.12);spot.y+=diam*.093;
      b.add("blob",0xe4d2a8,spot.x,spot.y,spot.z,diam*.083,diam*.076,diam*.081);
    }
  }
  function garden(c,kit,s,x,y,z,w,d,flowers){
    const {b,cyl,rod}=c;
    b.box(0x81523b,x,y+.19,z,w,.38,d);
    b.box(0xad8059,x,y+.397,z,w+.11,.082,d+.11);
    b.box(0x463c35,x,y+.452,z,w-.15,.058,d-.18);
    const foliage=[0x46664a,0x637e4c,0x809c56,0xa5a46b];
    const count=Math.ceil(w*d*4.1);
    for(let i=0;i<count;i++){
      const px=x+(s.r()-.5)*(w-.23),pz=z+(s.r()-.5)*(d-.24),height=.22+s.r()*.22;
      b.add("blob",foliage[i%4],px,y+.48+height*.51,pz,.20+s.r()*.16,height,.20+s.r()*.15,0,s.r()*tau,0);
      if(i%3!==0){
        const px2=px+(s.r()-.5)*.08,h=y+.63+height*1.2;
        cyl(0x526947,px2,h-.095,pz,.021,.23);
        for(let k=0;k<3;k++){
          const a=k*tau/3;
          b.add(kit.petal,flowers[(k+i)%flowers.length],px2+Math.cos(a)*.065,h,pz+Math.sin(a)*.065,.085,.045,.085);
        }
      }
    }
    for(let k=0;k<Math.min(4,Math.floor(w));k++){
      const a=x+(k+.5)/Math.min(4,Math.floor(w))*w-w*.5;
      const edge=z+d*.49;
      rod(v(a,y+.41,edge),v(a+.14,y-.56,edge+.22),.026,0x5b6649,true);
      for(let j=0;j<5;j++){
        const px=a+Math.sin(k+j)*.112,py=y+.4-j*.19,pz=edge+.13+j*.042;
        b.add("blob",foliage[(j+k)%4],px,py,pz,.15,.11,.09,0,0,j%2?.64:-.68);
      }
    }
  }
  function doors(c,kit,x,y,z,angle,w,h,paint){
    const {b}=c;
    const a=f=>[x+Math.sin(angle)*f,z+Math.cos(angle)*f];
    const [xa,za]=a(.035),[xb,zb]=a(.14),[xd,zd]=a(.17);
    b.add(kit.arch,0x332925,xa,y+h*.5,za,w*1.17,h*1.07,.23,0,angle,0);
    b.add(kit.arch,paint,xb,y+h*.48,zb,w,h*.96,.125,0,angle,0);
    for(const offset of [-.29,-.12,.06,.25]){
      b.box(0x705549,xd+Math.cos(angle)*offset*w,y+h*.44,zd-Math.sin(angle)*offset*w,.027,h*.79,.083,0,angle,0);
    }
    b.box(0x4a3b32,xd,y+h*.24,zd,w*.82,.079,.094,0,angle,0);
    b.add("blob",0xc9a162,xd+Math.cos(angle)*w*.29,y+h*.43,zd-Math.sin(angle)*w*.29,.102,.101,.103);
    b.box(0xb3a08e,x,y+.041,z,w*1.16,.09,.41,0,angle,0);
  }
  function cottage(s,kit,opts){
    const {x,y,z,w,d,h,tilt=0,turn=0,roof=0x895047,wall=0xb8ad90,door=0x657c69,awning=false,chase=0}=opts;
    const g=new THREE.Group();g.name="suspendedCastleHouse";g.position.set(x,y,z);g.rotation.set(tilt*.55,turn,tilt,"YXZ");s.root.add(g);
    const c=builder(kit),{b,rod,cyl}=c;
    house(c,kit,0,0,0,w,d,h,h*.52,roof,wall);
    const front=d*.5;
    doors(c,kit,-w*.26,.03,front+.048,0,Math.min(1.12,w*.22),h*.64,door);
    b.box(0x5f483a,-w*.25,.02,front+.44,w*.43,.23,.81);
    windowAt(b,kit,w*.23,h*.51,front+.058,Math.min(1.27,w*.27),h*.43,0);
    b.box(wood,w*.25,h*.26,front+.25,w*.38,.27,.40);
    for(let k=0;k<5;k++)b.add("blob",k%2?0x87935e:0x4d7150,w*.14+k*w*.052,h*.31,front+.29,.112,.12,.125);
    for(const side of [-1,1]){
      const px=w*.32*side;
      rod(v(px,-.025,front-.24),v(px,-1.21,front-.68),.13,0x5a453b);
      b.box(0x765844,px,.04,front+.27,.12,.16,.80);
    }
    const style=Math.abs(Math.round((x+z)*7))%5;
    if(style===1||style===4){
      // A lean-to over a boarded workshop. One board has slipped below the sill.
      const sign=x<0?-1:1,side=sign*(w*.50+.48);
      b.box(wall,side,h*.32,.14,1.16,h*.64,d*.77);
      b.box(roof,side,h*.72,.14,1.68,.16,d*.90,0,0,-sign*.32);
      for(let j=0;j<6;j++)b.box(wood,side+sign*.60,h*.38+(j===2?-.18:0),-.32*d+j*d*.128,.13,h*.60,d*.11,0,.03,sign*.04);
    }else if(style===2){
      const bay=w*.21;
      b.box(wood,bay,h*.51,front+.47,w*.43,h*.48,.88);
      windowAt(b,kit,bay,h*.53,front+.93,w*.31,h*.38,0);
      b.box(roof,bay,h*.80,front+.55,w*.53,.17,1.3,.21);
    }else if(style===3){
      const face=-w*.26;
      for(let j=0;j<3;j++)b.box(wood,face,h*(.48+j*.09),front+.23,w*.30,.17,.14,0,0,.10+j*.045);
    }
    if(chase>0){
      const px=w*.30,pz=-d*.24;
      cyl(0x654c43,px,h+chase*.6,pz,.49,chase*1.48);
      cyl(soot,px,h+chase*1.31,pz,.60,.15);
    }
    if(awning){
      for(let i=0;i<8;i++){
        const left=(i-4)*w*.119,right=left+w*.119,positions=[],col=i%2?0x975047:0xcab994;
        function sail(px,u){
          return v(px,h*.83-.27*u-.16*Math.sin(Math.PI*u)-.09*(1-Math.abs(px/(w*.5))),front+.04+1.21*u);
        }
        for(let j=0;j<4;j++){
          const a=sail(left,j/4),b=sail(right,j/4),d=sail(left,(j+1)/4),e=sail(right,(j+1)/4);
          for(const p of [a,d,b,b,d,e,d,a,b,d,b,e])positions.push(...p.toArray());
        }
        const hem=sail((left+right)*.5,1);hem.y-=.21;
        for(const p of [sail(left,1),hem,sail(right,1),sail(right,1),hem,sail(left,1)])positions.push(...p.toArray());
        const strip=new THREE.BufferGeometry();strip.setAttribute("position",new THREE.Float32BufferAttribute(positions,3));strip.computeVertexNormals();
        b.add(strip,col,0,0,0,1,1,1);strip.dispose();
      }
      for(const side of [-1,1])rod(v(side*w*.47,h*.82,front+.06),v(side*w*.47,h*.73,front+.95),.056,wood);
    }
    const model=b.finish(g,"roofTimberDoorsAndWindows");finishSurface(s,model,false,{wall,roof,door,seed:Math.round(s.r()*4)/4});
    s.sprung.push({object:g,rest:tilt,angle:0,velocity:0,phase:s.r()*tau,stiffness:15+s.r()*13});
    model.castShadow=true;
  }
  function rail(c,kit,a,b,h,woodTop=false){
    const length=a.distanceTo(b),count=Math.max(2,Math.ceil(length/.94));
    for(let i=0;i<=count;i++){
      const p=a.clone().lerp(b,i/count),top=v(p.x,p.y+h,p.z);
      c.rod(p,top,i%3? .059:.107,iron);
      if(i%3===0)c.b.add(kit.petal,brass,top.x,top.y+.035,top.z,.105,.10,.105);
    }
    for(const k of [.29,1]){
      const aa=v(a.x,a.y+h*k,a.z),bb=v(b.x,b.y+h*k,b.z);
      c.rod(aa,bb,k===1?.093:.047,k===1&&woodTop?0x967359:patina,k===1);
    }
  }
  function terrace(s,c,kit,{x,y,z,w,d,side,plants=true,door=false}){
    const {b,rod,cyl}=c;
    b.box(iron,x,y-.31,z,w+.12,.57,d+.09);
    for(let j=0;j<Math.ceil(d/.38);j++){
      b.box([0xa38763,0x80644e,0x8f7458,0xaf8a60][j%4],x,y-.021,z-d*.5+.19+j*.38,w,.075,.367);
    }
    const edge=x+w*.5*side,inner=x-w*.5*side;
    rail(c,kit,v(edge,y,z-d*.5),v(edge,y,z+d*.5),.86,true);
    for(const end of [-1,1])rail(c,kit,v(edge,y,z+end*d*.5),v(inner,y,z+end*d*.5),.86,true);
    for(const t of [-.36,0,.36]){
      const bz=z+d*t;
      rod(v(edge,y-.29,bz),v(inner-side*2.6,y-3.7,bz+.23),.245,wood);
      rod(v(edge-side*.44,y-.41,bz),v(inner-side*.23,y-2.6,bz),.132,copper,true);
    }
    if(plants){
      garden(c,kit,s,side<0?x-w*.22:x+w*.22,y,z-d*.25,w*.43,Math.min(1.2,d*.23),[0xe9ae59,0xe4c4b0,0xad7792]);
      garden(c,kit,s,x,y,z+d*.31,w*.46,Math.min(1.02,d*.24),[0xd3c4da,0xc98c89,0xf3cc68]);
      const strip=edge-side*.34,greens=[0x4e704a,0x698e4b,0x779d5e,0xa6a66a];
      const blooms=[0xb76b7c,0xd4959d,0xeac269,0xb3a3cb,0xedd8aa];
      b.box(0x714b37,strip,y+.22,z,.67,.44,d*.69);
      b.box(0x3b392e,strip,y+.455,z,.59,.053,d*.65);
      for(let j=0;j<11;j++){
        const pz=z+(j-5)*d*.059,high=.25+s.r()*.38;
        const px=strip+side*s.r()*.24;
        b.add("blob",greens[j%4],px,y+.52+high*.57,pz,.33,high,.40,0,s.r()*tau,.11);
        b.add("blob",greens[(j+1)%4],px-side*.18,y+.83+high*.46,pz+.18,.18,.27,.20);
        for(let f=0;f<3;f++)b.add(kit.petal,blooms[(j+f)%5],px+side*(f-.95)*.15,y+.65+high+s.r()*.21,pz+s.r()*.31-.15,.095,.082,.093);
      }
      for(let j=0;j<5;j++){
        const pz=z+(j-2)*d*.12,drop=.91+s.r()*.82;
        const path=[v(edge-side*.15,y+.57,pz),v(edge+side*.13,y+.20,pz+.08),v(edge+side*.25,y-drop*.48,pz+.12),v(edge+side*.52,y-drop,pz-.11)];
        for(let part=1;part<path.length;part++){
          rod(path[part-1],path[part],.029,0x526341,true);
          for(let i=0;i<3;i++){
            const leaf=path[part-1].clone().lerp(path[part],i/3);
            leaf.z+=(i%2?1:-1)*.142;
            b.add("blob",greens[(i+j+part)%4],leaf.x,leaf.y,leaf.z,.16,.135,.21,0,i*.72,(i%2?1:-1)*.56);
          }
        }
      }
      cyl(wood,x,y+.53,z+.28,1.15,.075);cyl(iron,x,y+.24,z+.28,.10,.55);
      for(const sign of [-1,1]){
        b.box(patina,x+sign*.81,y+.29,z+.28,.46,.11,.49);
        for(const zz of [-.17,.17])b.box(wood,x+sign*.81,y+.13,z+.28+zz,.055,.27,.054);
      }
    }
    if(door){
      b.box(0x9f9688,inner-side*.24,y+1.10,z,1.10,2.36,2.55);
      doors(c,kit,inner+side*.35,y,z,side*Math.PI/2,1.26,2.08,0x6f7367);
    }
  }
  function stair(c,kit,a,b,width){
    const n=Math.max(5,Math.ceil(Math.abs(b.y-a.y)/.28));
    const flat=v(b.x-a.x,0,b.z-a.z),theta=Math.atan2(flat.x,flat.z);
    const step=flat.length()/n,side=v(Math.cos(theta),0,-Math.sin(theta));
    for(let j=0;j<n;j++){
      const p=a.clone().lerp(b,(j+.5)/n);
      c.b.box(j%2?0x8c7256:0x98795d,p.x,p.y-.05,p.z,width,.108,step+.022,0,theta,0);
    }
    for(const sign of [-1,1]){
      const offset=side.clone().multiplyScalar(sign*width*.44);
      rail(c,kit,a.clone().add(offset),b.clone().add(offset),.68,true);
      const under=v(0,-.23,0);
      c.rod(a.clone().add(offset).add(under),b.clone().add(offset).add(under),.18,iron);
    }
  }
  // A rolled pressure vessel has a flared shoulder, a pinched waist, and a separately forged cap.
  // Ring coordinates follow the local centreline so a canted tower still joins its neighbours.
  function pressureTower(s,kit,spec){
    const [x,y,z,rx,rz,height,lean,variant]=spec;
    const pivot=new THREE.Group();pivot.position.set(x,y,z);pivot.name="castlePressureTurret";s.root.add(pivot);
    const rings=[[0,.67],[.07,.80],[.14,.88],[.23,.81],[.36,.76],[.51,.84],[.55,.97],[.59,1.02],[.63,1.01],[.66,.94],[.76,.93],[.85,.83],[.93,.63],[.98,.36],[1,.045]];
    const c=builder(kit),pos=[],colors=[],normals=[],uv=[];
    const tin=[0x544b42,0x685751,0x78695d,0x716652],cap=[0x505e62,0x5b6767,0x6c6960,0x4e5758];
    function radiusAt(h){
      let i=1;while(i<rings.length-1&&rings[i][0]<h)i++;
      const [lo,a]=rings[i-1],[hi,b]=rings[i];const base=a+(b-a)*(h-lo)/(hi-lo);
      const waist=[.01,-.19,.11,-.065,.15,-.17][variant];
      return base+waist*Math.sin(h*Math.PI)**2+.045*Math.sin(h*8+variant)*Math.sin(h*Math.PI);
    }
    function skin(h,a,offset=0){
      const wobble=1+.035*Math.sin(3*a+variant+h*3)+.018*Math.cos(5*a-4*h+variant);
      const radius=radiusAt(h)*wobble;
      return v(h*lean+(rx*radius+offset)*Math.sin(a),height*h+.22*Math.sin(2*a+variant)*Math.sin(h*Math.PI),.15*lean*h+(rz*radius+offset)*Math.cos(a));
    }
    for(let row=0;row<rings.length-1;row++){
      const [bottom]=rings[row],[top]=rings[row+1],count=13+variant%4;
      for(let k=0;k<count;k++){
        const angle=(k+(row>8?.25:0))*tau/count,arc=tau/count;
        const palette=row>=8?cap:tin;
        const col=linear(row===6||row===7?[0x8b8876,0x877a69,0x96897c][(k+variant)%3]:palette[Math.floor(s.r()*palette.length)]);
        const patch=(f,g)=>skin(bottom+(top-bottom)*g,angle+arc*f,.035*Math.sin(k*32.51));
        for(let j=0;j<4;j++){
          for(const [f,g] of [[j/4,0],[j/4+.25,0],[j/4,1],[j/4+.25,0],[j/4+.25,1],[j/4,1]]){
            const p=patch(f,g),a=angle+arc*f,h=Math.min(.998,Math.max(.002,bottom+(top-bottom)*g));
            const normal=skin(h,a+.002).sub(skin(h,a-.002)).cross(skin(h+.001,a).sub(skin(h-.001,a))).normalize();
            pos.push(...p.toArray());normals.push(...normal.toArray());colors.push(col.r,col.g,col.b);uv.push(f,g);
          }
        }
        if(row===7||row===3||row===10){
          const p=skin(bottom+.014,angle+.12*arc,.035);
          c.b.add("blob",0x7d7064,p.x,p.y,p.z,.13,.13,.13);
        }
        if(row===8&&k%4!==1){
          const p=skin(bottom+.012,angle+arc*.40,.09);
          c.b.box(0x8b8174,p.x,p.y,p.z,rx*arc*.64,.74+s.r()*.95,.27,0,angle+arc*.40,(s.r()-.5)*.12);
        }
      }
    }
    const geo=new THREE.BufferGeometry();
    for(const [name,array,size] of [["position",pos,3],["normal",normals,3],["color",colors,3],["panelUv",uv,2]])geo.setAttribute(name,new THREE.Float32BufferAttribute(array,size));
    const shell=mesh(pivot,geo,new THREE.MeshStandardMaterial(),"turretShell");finishSurface(s,shell,true);
    for(const [a,h,d] of (variant===1||variant===4?[[Math.PI+.38,.75,rx*.25]]:[[Math.PI+.26,.79,rx*.27],[Math.PI-.34,.765,rx*.24]])){
      const yaw=a+[.0,.55,-.68,-.48,1.05,-1.3][variant];
      const p=skin(h,yaw,-.13),direction=v(Math.sin(yaw),.08,Math.cos(yaw)).normalize();
      const end=p.clone().addScaledVector(direction,d*(variant===0?.28:.18));
      c.rod(p,end,d*1.02,0x655b50,true);porthole(c,kit,end,direction,d,0x252728);
    }
    // Curved sheet-metal repairs overlap the rolled seams at their edges. Some are
    // cool galvanized replacements, others blackened copper with exposed bolt heads.
    for(let k=0;k<8;k++){
      const h=.16+s.r()*.55,a=Math.PI+(s.r()-.5)*4,w=.65+s.r()*1.27,d=.7+s.r()*1.84;
      const p=skin(h,a,.07);
      c.b.box([0x716653,0x645349,0x757f77,0x766a59][k%4],p.x,p.y,p.z,w,d,.12,0,a,(s.r()-.5)*.18);
      for(const dx of [-.34,.34])for(const dy of [-.39,.39]){
        const r=p.clone().add(v(dx*w*Math.cos(a)+.11*Math.sin(a),dy*d,-dx*w*Math.sin(a)+.11*Math.cos(a)));
        c.b.add("blob",0x655d52,r.x,r.y,r.z,.073,.075,.068);
      }
    }
    // A chain of U-shaped repair staples follows the curved shell with both ends bolted into the plate.
    for(let j=0;j<Math.floor(height*.58);j++){
      const h=.10+j*.8/height,a=3.94+.11*Math.sin(h*6+variant);
      const left=skin(h,a-.54/rx,.01),right=skin(h,a+.54/rx,.01);
      const outward=v(Math.sin(a)*.30,-.075,Math.cos(a)*.30);
      const l=left.clone().add(outward),r=right.clone().add(outward);
      c.rod(left,l,.075,iron,true);c.rod(l,r,.085,0x574e43,true);c.rod(r,right,.075,iron,true);
      for(const p of [left,right])c.b.add("blob",0x968574,p.x,p.y,p.z,.13,.13,.13);
    }
    const details=c.b.finish(pivot,"turretBrowsPortsAndLadder");finishSurface(s,details);
    s.sprung.push({object:pivot,rest:0,angle:0,velocity:0,phase:variant*.81,stiffness:13+variant});
    return pivot;
  }

  function upperWorks(s,kit){
    // Staggered fore and aft centres keep the roof unobstructed and the skyline off balance.
    for(const spec of [
      [-1,-38,4,15.2,17.8,34.9,1.5,2],[-6.8,-29.4,-5.6,11.1,12.8,27.7,-.9,0],
      [7.0,-41.3,-17.1,10.0,10.5,27.4,2.5,3],[-14.1,-39,-9.6,7.3,8.3,18.3,-2.7,1],
      [9.4,-32.8,13.5,9.1,10.9,25.2,1.2,4],[-10.8,-26.2,17.8,7.3,7.6,22.4,-1.6,5]
    ])pressureTower(s,kit,spec);
    // Brick drum seated into the shoulder under the playing surface, with a projecting
    // wheelhouse, an off-centre watch cupola and timber braces under the eaves.
    const crown=builder(kit),wall=0xbaa986,tile=0x865246;
    crown.cyl(wall,0,-4.9,6,19.3,7.9,28.5);
    crown.cyl(0x5e574b,0,-1.14,6,19.7,.45,28.9);
    for(let i=0;i<16;i++){
      const a=i*tau/16,x=Math.sin(a)*9.58,z=6+Math.cos(a)*14.1,dir=v(Math.sin(a),0,Math.cos(a));
      if(i%3!==1)windowAt(crown.b,kit,x,-3.45,z,1.14,2.35,a);
      crown.rod(v(x,-1.4,z),v(x-dir.x*1.2,-5.42,z-dir.z*1.2),.25,wood);
    }
    const crowning=crown.b.finish(s.root,"underDeckMasonryAndLookout");finishSurface(s,crowning,false,{roof:tile,wall,door:wood,seed:.50});
    const lantern=builder(kit),lx=-11.5,lz=11.4;
    lantern.cyl(0x78725f,lx,-1.51,lz,3.16,5.12,3.19);
    lantern.cyl(0x736452,lx,1.02,lz,3.65,.34,3.68);
    lantern.cyl(0x536569,lx,2.44,lz,2.84,2.65,2.84);
    for(let j=0;j<8;j++){
      const a=j*tau/8,p=v(lx+1.45*Math.sin(a),2.44,lz+1.45*Math.cos(a));
      lantern.b.box(0xa69c73,p.x,p.y,p.z,.78,1.48,.16,0,a,0);
      lantern.b.box(0x4b534e,p.x+.09*Math.sin(a),p.y,p.z+.09*Math.cos(a),.58,1.19,.05,0,a,0);
    }
    lantern.b.add(kit.cone,0x756457,lx,4.49,lz,4.25,1.71,4.25,0,0,.13);
    lantern.rod(v(lx,5.15,lz),v(lx-.27,6.86,lz+.12),.08,iron,true);
    finishSurface(s,lantern.b.finish(s.root,"octagonalWatchLantern"));
    // Long lattice arms break the silhouette. Uneven tension wires return to the barrel shoulder.
    const crane=builder(kit);
    for(const side of [-1,1]){
      const a=v(side*15,-15.5,9),b=v(side*(side<0?25:22),-9,13),brace=v(a.x,-18.8,a.z);
      crane.rod(a,b,.17,iron,true);crane.rod(brace,b,.19,iron,true);
      for(let i=0;i<7;i++){
        const u=i/7,d=(i+1)/7;
        crane.rod(a.clone().lerp(b,u),brace.clone().lerp(b,d),.085,iron,true);
        crane.rod(brace.clone().lerp(b,d),a.clone().lerp(b,d),.064,copper,true);
      }
      crane.rod(b,v(side*10.4,-3,10),.046,iron,true);
      crane.cyl(0x766855,b.x,b.y-.46,b.z,.6,.85,.51);
    }
    finishSurface(s,crane.b.finish(s.root,"riggingAndDerricks"));


    const joinery=builder(kit);
    const leanRoof=0x894f40,oldWall=0xb3a694;
    // A shallow curved service gallery links the inhabited rooms across the front waist.
    const curve=new THREE.CatmullRomCurve3([v(-17.0,-31.5,-11.9),v(-13.5,-30.8,-17.1),
      v(-5,-30.15,-19.5),v(1.9,-28.9,-22.4),v(6.6,-27.7,-22.1)]);
    for(let i=0;i<23;i++){
      const q=curve.getPointAt(i/23),next=curve.getPointAt((i+1)/23);
      const tangent=next.clone().sub(q),along=Math.atan2(-tangent.z,tangent.x);
      const mid=q.clone().lerp(next,.5),over=v(Math.sin(along)*.71,0,Math.cos(along)*.71);
      joinery.b.box(wood,mid.x,mid.y,mid.z,tangent.length()+.03,.24,1.55,0,along,0);
      if(i%2===0)joinery.rod(q.clone().sub(over),q.clone().sub(over).add(v(0,.9,0)),.067,iron,true);
      joinery.rod(q.clone().sub(over).add(v(0,.9,0)),next.clone().sub(over).add(v(0,.9,0)),.077,iron,true);
      if(i%4===0)joinery.rod(q.clone().sub(over),q.clone().add(over).add(v(0,-2.4,.4)),.18,wood);
    }
    for(const [x,y,z,w,h,turn] of [[-6.2,-30.7,-18.9,5.2,4.2,3.16],[-1.6,-29.7,-20.4,4.25,3.5,2.86]]){
      joinery.b.box(oldWall,x,y+h*.5,z,w,h,2.25,.025,turn,-.055);
      joinery.b.box(leanRoof,x,y+h+.14,z-.18,w+.43,.26,3.04,-.20,turn,-.055);
      for(const side of [-1,1])windowAt(joinery.b,kit,x+side*w*.22,y+h*.62,z-1.13,.91,1.35,Math.PI);
    }
    duct(joinery,kit,[v(-1.2,-15.3,-16),v(-2.4,-17.8,-19.2),v(-4.8,-20.3,-18.6),v(-4.4,-24,-17.9),v(-2,-25.3,-16)],.46,0x697c73);
    finishSurface(s,joinery.b.finish(s.root,"waistWorkshopAndCatwalk"),false,{wall:oldWall,roof:leanRoof,door:wood,seed:.75});
    const dwellings=[
      [-12,-5.2,5.7,5.9,8.2,4.3,-1.63,.08,0xaf7551,0xc3b29b],
      [9.6,-7.9,-9.7,5.1,6.8,4.7,2.70,-.11,0x694c40,0xc4b295],
      [-9.3,-13.9,-15.9,6.9,4.6,3.5,3.35,-.08,0xa05a40,0xb3a797],
      [11.4,-18.6,-15.9,6.1,4.1,3.1,2.86,.10,0x957047,0xc6b48e],
      [-15.5,-22.1,6.3,4.7,5.3,4.3,-1.48,-.11,0x665448,0xc2b49b],
      [17.2,-25.7,9.1,4.7,6.7,3.8,1.72,.12,0x964e40,0xb5aea0],
      [-17,-29.6,-12.5,5.5,3.9,3.9,-2.17,-.15,0xab6a42,0xb4a186],
      [2.3,-23.4,23.4,7.8,4.0,4.5,.12,.09,0x97654e,0xbfad8f]
    ];
    for(const [i,[x,y,z,w,d,h,turn,tilt,roof,wall]] of dwellings.entries())
      cottage(s,kit,{x,y,z,w,d,h,turn,tilt,roof,wall,awning:i===0||i===3||i===4,chase:i%3===2?1.3:0});
    const c=builder(kit);
    for(const [x,y,z,k] of [[-17,-21.6,-7,-1],[-13,-11.3,11,-1],[15,-16.8,9,1]]){
      for(let j=0;j<2;j++){
        const a=v(x+k*j*.64,y,z),b=v(x+k*(2.8+j*.38),y-3,z+2);
        duct(c,kit,[a,b,v(b.x+.9*k,b.y-3.6,z+2.9),v(x-k*1.5,y-7.25,z+4)],j?.29:.52,j?0x6d806e:0x8a644c);
      }
    }
    const m=c.b.finish(s.root,"externalFeedAndReturnPipes");finishSurface(s,m);
  }

  function sternWing(s,kit,side){
    const joint=new THREE.Group();joint.name="castleSternWing";joint.position.set(side*15,-50,17);s.root.add(joint);
    const c=builder(kit),pos=[],colors=[];
    const fingers=[v(0,1,0),v(side*9,7,5),v(side*16,12,12),v(side*15,1.4,15),v(side*12,-6,13),v(side*7,-11.3,9),v(side,-9,2)];
    const knuckle=v(side*4.2,1.2,2.5);
    for(let k=1;k<fingers.length-1;k++){
      const a=fingers[k],b=fingers[k+1],shade=linear([0x6c5350,0x91715a,0x715253,0x725749,0x8c6a56][k-1]);
      const point=(u,w)=>{
        const edge=a.clone().lerp(b,u),scallop=Math.sin(Math.PI*u);
        edge.lerp(knuckle,.17*scallop);
        const p=knuckle.clone().lerp(edge,w);p.z+=Math.sin(Math.PI*w)*scallop*2.1;return p;
      };
      for(let j=0;j<5;j++)for(let i=0;i<6;i++)
        for(const [xx,yy] of [[0,0],[1,0],[0,1],[1,0],[1,1],[0,1]]){
          const p=point((i+xx)/6,(j+yy)/5);pos.push(...p.toArray());colors.push(shade.r,shade.g,shade.b);
        }
      c.rod(knuckle,b,k===2?.35:.20,0x4d514b,true);
    }
    duct(c,kit,[v(0,-3,0),knuckle,fingers[1],fingers[2]],.35,0x97836a,false);
    const geo=new THREE.BufferGeometry();geo.setAttribute("position",new THREE.Float32BufferAttribute(pos,3));geo.setAttribute("color",new THREE.Float32BufferAttribute(colors,3));geo.computeVertexNormals();
    const m=mesh(joint,geo,new THREE.MeshLambertMaterial({side:THREE.DoubleSide}),"scallopedWingMembrane");finishSurface(s,m);
    finishSurface(s,c.b.finish(joint,"articulatedWingSpars"));
    s.sprung.push({object:joint,rest:0,angle:0,velocity:0,phase:side*2,stiffness:7.2});
  }

  function sternPropeller(s,kit){
    const c=builder(kit),joint=new THREE.Group();joint.name="castleTailPropeller";joint.position.set(2,-45,39);s.root.add(joint);
    for(const x of [-4,4]){
      c.rod(v(x,-48,27),v(2,-45,38.8),.39,iron,true);
      c.rod(v(x,-42,26),v(2,-45,38.8),.28,copper,true);
    }
    finishSurface(s,c.b.finish(s.root,"sternDriveTruss"));
    const rotor=builder(kit);
    rotor.cyl(0x826c54,0,0,0,1.8,2.2,1.8,Math.PI/2);
    for(let i=0;i<3;i++){
      const a=i*tau/3;
      rotor.b.add("sphere",0x664e3d,3.05*Math.cos(a),3.05*Math.sin(a),.14,3.42,.74,.23,0,-.20,a+.12);
    }
    finishSurface(s,rotor.b.finish(joint,"laminatedPropeller"));return joint;
  }

  function turnipVisitor(s,kit){
    const pivot=new THREE.Group();pivot.name="castleTurnipVisitor";s.root.add(pivot);
    const c=builder(kit),{b,cyl,rod}=c,coat=0x302d35;
    rod(v(0,0,0),v(-.03,1.96,.05),.095,0x715646,true);
    for(const sign of [-1,1]){
      rod(v(0,1.71,0),v(sign*.94,1.78,.04),.17,coat,true);
      b.add("blob",0xd1bfa4,sign*.98,1.75,.035,.13,.085,.08);
      b.add(kit.cone,coat,sign*.14,.92,.03,.45,.85,.31,.11,0,sign*.22);
    }
    b.add("sphere",coat,0,1.42,0,.31,.51,.19);
    b.add(kit.petal,0xe5d6b9,0,1.64,-.18,.14,.19,.036);
    b.add(kit.petal,0xab5c55,0,1.69,-.20,.15,.052,.04);
    b.add("sphere",0xe2d4b2,0,2.06,0,.22,.225,.2);
    for(const sign of [-1,1])b.add("blob",0x342e2b,sign*.088,2.08,-.176,.033,.037,.025);
    b.add(kit.cone,0xa5684f,-.01,2.02,-.24,.079,.19,.08,-1.2);
    cyl(coat,-.045,2.26,0,.65,.057,.53,0,0,.10);cyl(coat,-.072,2.42,0,.36,.34,.32,0,0,.10);
    cyl(0x805d50,-.058,2.32,0,.37,.065,.33,0,0,.10);
    const m=c.b.finish(pivot,"tailcoatHatAndCrossbar");m.castShadow=true;pivot.scale.setScalar(1.28);
    const stops=[v(-9.3,1.07,-9),v(-9.3,1.07,15),v(9.3,1.07,17),v(9.3,1.07,-8)];
    // Each route follows the rail around the outside of the playable space.
    stops.push(v(-12,1.47,5.70),v(-11.70,5.41,11.4),v(-16.17,-17.5,5.6),v(-17.72,-25.25,-12.9),v(-22.45,lowerDeck-9.3,-14.4));
    return {pivot,stops,at:0,next:1,start:0,wait:21+s.r()*28,duration:2.7};
  }
  function visit(s,t){
    const e=s.castle.visitor;
    if(t<e.start){e.start=t;e.wait=32;e.at=0;e.next=1;}
    const a=e.stops[e.at],b=e.stops[e.next],elapsed=t-e.start-e.wait;
    if(elapsed<=0){e.pivot.position.copy(a);e.pivot.rotation.z=.045*Math.sin(t*1.4);return;}
    const u=Math.min(1,elapsed/e.duration),arc=Math.sin(Math.PI*u);
    e.pivot.position.copy(a).lerp(b,u);
    if(e.at>=6||e.next>=6)e.pivot.position.x-=2.9*arc;
    if(a.x*b.x<0)e.pivot.position.z+=(a.z+b.z>0?1:-1)*7*arc;
    e.pivot.position.y+=4.8*4*u*(1-u);e.pivot.rotation.z=arc*.27+Math.sin(u*tau)*.08;
    if(u===1){
      e.at=e.next;
      const choices=[ [1,3,5],[0,2,4],[1,3],[0,2],[1,5,6],[0,4],[4,7],[6,8],[7] ][e.at];
      e.next=choices[Math.floor(s.r()*choices.length)];e.duration=1.45+.047*e.stops[e.next].distanceTo(e.stops[e.at]);e.start=t;e.wait=24+s.r()*51;
    }
  }

  // Each parcel is indexed by its birth tick. After emission it lives in pasture space:
  // the moving deck passes underneath while buoyancy, shear and entrainment disperse it.
  function chimneyPlumes(s,stacks){
    const perStack=s.mobile?10:18,count=stacks.length*perStack,life=9.8;
    const base=new THREE.PlaneGeometry(2,2),geo=new THREE.InstancedBufferGeometry();
    geo.index=base.index;geo.setAttribute("position",base.attributes.position);base.dispose();
    const centres=new THREE.InstancedBufferAttribute(new Float32Array(count*3),3);
    const parcels=new THREE.InstancedBufferAttribute(new Float32Array(count*4),4);
    centres.setUsage(THREE.DynamicDrawUsage);parcels.setUsage(THREE.DynamicDrawUsage);
    geo.setAttribute("centre",centres);geo.setAttribute("parcel",parcels);geo.instanceCount=count;
    const size=128,data=new Uint8Array(size*size*4);
    for(let i=0;i<data.length;i+=4){data[i]=Math.floor(s.r()*256);data[i+1]=data[i];data[i+2]=data[i];data[i+3]=255;}
    const noise=new THREE.DataTexture(data,size,size,THREE.RGBAFormat);
    noise.minFilter=noise.magFilter=THREE.LinearFilter;noise.wrapS=noise.wrapT=THREE.RepeatWrapping;noise.needsUpdate=true;
    const m=new THREE.ShaderMaterial({
      transparent:true,depthWrite:false,uniforms:{volumeNoise:{value:noise}},
      vertexShader:`attribute vec3 centre; attribute vec4 parcel; varying vec2 disc; varying vec4 puff;
        void main(){disc=position.xy;puff=parcel;vec4 eye=modelViewMatrix*vec4(centre,1.);
          eye.xy+=disc*parcel.x;gl_Position=projectionMatrix*eye;}`,
      fragmentShader:`uniform sampler2D volumeNoise; varying vec2 disc; varying vec4 puff;
        float n3(vec3 p){vec3 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);
          vec2 a=i.xy+vec2(37.,17.)*i.z+f.xy+.5;
          return mix(texture2D(volumeNoise,a/128.).r,texture2D(volumeNoise,(a+vec2(37.,17.))/128.).r,f.z);}
        void main(){float rr=dot(disc,disc);if(rr>.995)discard;
          float span=sqrt(1.-rr),depth=0.,illum=0.;
          for(int i=0;i<${s.mobile?4:6};i++){
            float h=(float(i)+.5)/${s.mobile?"4.":"6."};
            vec3 p=vec3(disc,(2.*h-1.)*span);
            vec3 q=p*2.7+vec3(puff.z,puff.y*2.3,puff.z*.34);
            float eddy=.66*n3(q)+.34*n3(q*2.34+3.1);
            float density=smoothstep(.10,.58,1.-length(p)+.83*(eddy-.52));
            depth+=density;illum+=density*(.55+.31*dot(p,vec3(-.52,.78,.35))+.18*eddy);}
          float alpha=(1.-exp(-depth*span*${s.mobile?".59":".39"}))*puff.w;
          vec3 soot=mix(vec3(.023,.025,.032),vec3(.36,.37,.36),clamp(puff.y*.73+illum/max(.01,depth)*.24,0.,1.));
          gl_FragColor=vec4(soot,alpha);
          #include <tonemapping_fragment>
          #include <encodings_fragment>
        }`
    });
    m.map=noise;
    const clouds=mesh(s.root,geo,m,"risingChimneyExhaust");clouds.frustumCulled=false;
    const all=Array.from({length:count},()=>({p:v(0,0,0),sort:0}));
    const direction=v(0,0,-1);
    const hash=n=>{const k=Math.sin(n*127.1+311.7)*43758.5453;return k-Math.floor(k);};
    return t=>{
      camera.getWorldDirection(direction);
      for(const [i,[x,z,y,r]] of stacks.entries()){
        const interval=life/perStack,clock=t+i*.937,latest=Math.floor(clock/interval);
        for(let j=0;j<perStack;j++){
          const birth=latest-j,age=clock-birth*interval,u=age/life,id=birth+i*971;
          const p=all[i*perStack+j],seed=hash(id),spread=age*.22;
          const flow=1-Math.exp(-age*.74);
          p.p.set(x+age*(1.23+seed*.34)+.087*age*age+spread*Math.sin(seed*8+age*.49),
            y+age*(1.48+.13*r)+2.8*flow+spread*.75*Math.sin(seed*7+age*.51),
            z+age*travelSpeed+age*.12+spread*Math.cos(seed*6+age*.48));
          p.size=r*(.88+.35*seed)+age*(.50+.16*seed);
          p.u=u;p.seed=seed*55;p.opacity=(.63+.15*seed)*smooth(age,0,.40)*(1-smooth(u,.45,1));p.sort=p.p.dot(direction);
        }
      }
      // Sort a separate list: the identity and birth history of a parcel never depend on view direction.
      all.sort((a,b)=>b.sort-a.sort);
      for(let i=0;i<count;i++){
        const e=all[i];centres.setXYZ(i,e.p.x,e.p.y,e.p.z);
        parcels.setXYZW(i,e.size,e.u,e.seed,e.opacity);
      }
      centres.needsUpdate=parcels.needsUpdate=true;
    };
  }

  function makeHull(s,kit){
    let c=builder(kit),{b,cyl,rod}=c;
    const start=s.root.children.length;
    const rust=[0x6b524d,0x735246,0x80594c,0x5b4949,0x8b644e,0x6d544a];
    const cold=[0x505f64,0x5a6c70,0x69736f,0x494f58,0x6e6e62,0x626d6e];
    const crown=[0x5a676d,0x69756c,0x495761,0x6f6c5e,0x5b6867];
    const bulbs=[
      {x:-.7,y:-19.9,z:2.7,rx:20.7,ry:17.65,rz:24.2,palette:rust,rows:9,columns:18,seed:.9},
      {x:-7.6,y:-9.5,z:-3.3,rx:11.5,ry:8.10,rz:15.9,palette:cold,rows:7,columns:14,seed:2.3},
      {x:1.9,y:-8.7,z:-19.7,rx:10.25,ry:7.6,rz:9.30,palette:crown,rows:6,columns:13,seed:1.2},
      {x:2.85,y:-21.1,z:-24,rx:11.15,ry:8.25,rz:9.10,palette:rust,rows:7,columns:15,seed:1.6},
      {x:3.6,y:-28.25,z:-27.4,rx:8.95,ry:3.65,rz:8.3,palette:[0x8c6655,0xa2765f,0x74574f,0x94715c],rows:5,columns:14,seed:2.4},
      {x:-17.1,y:-18.05,z:-3.2,rx:7.3,ry:9.25,rz:11.05,palette:rust,rows:7,columns:14,seed:3.2},
      {x:18.15,y:-15.3,z:6.45,rx:7.2,ry:10.6,rz:8.75,palette:cold,rows:7,columns:13,seed:4.5},
      {x:-12.55,y:-10.3,z:18.8,rx:6.95,ry:8.2,rz:9.05,palette:rust,rows:7,columns:13,seed:1.0},
      {x:9.8,y:-18.2,z:22.4,rx:12.15,ry:10.5,rz:8.1,palette:cold,rows:7,columns:12,seed:3.9},
      {x:-8.75,y:-29.25,z:-12.8,rx:8.3,ry:6.75,rz:9.2,palette:cold,rows:6,columns:12,seed:4.9}
    ];
    for(const pod of bulbs)armoredBulb(s,c,kit,pod);

    // Brass eyes above the overlapping front plates, with a long, asymmetric lower jaw.
    for(const [x,y,z,diam,angle] of [[-1.6,-7.15,-28.65,3.48,-.33],[5.04,-6.5,-29.11,2.81,.23],[-4.7,-19.8,-31.0,2.0,-.57],[7.5,-20.2,-32.07,1.94,.48]]){
      porthole(c,kit,v(x,y,z),v(Math.sin(angle),0,-Math.cos(angle)),diam,y>-10?0x3c4949:0x252728);
    }
    // The nose is a weather-beaten projecting half-door, with one hanging shutter.
    const nose=builder(kit);
    nose.b.box(0x695046,1.85,-19.5,-32.78,2.94,3.62,.49,.10,-.11,-.05);
    for(let i=0;i<5;i++){
      nose.b.box(wood,.63+i*.58,-19.35+s.r()*.27,-33.10,.52,3.08+s.r()*.30,.18,.095,-.10,-.045);
    }
    nose.b.box(0x42504a,1.83,-18.54,-33.26,2.86,.14,.13,0,-.08,-.10);
    const gate=nose.b.finish(s.root,"rivetedSnoutShutter");finishSurface(s,gate,false,{roof:0x865246,wall:0xaaa894,door:wood,seed:.75});
    const mouthBack=v(3.25,-25.6,-32.28),mouthFront=v(3.65,-25.75,-34.65);
    const mouthDir=mouthFront.clone().sub(mouthBack).normalize();
    b.add("sphere",0x221d1c,3.6,-25.6,-33.05,7.30,1.59,2.1,0,.12,.047);
    duct(c,kit,[v(-3.95,-25.7,-32.9),v(-1.7,-27.1,-34.7),v(3.5,-27.55,-35.32),
      v(8.3,-26.9,-34.3),v(10.2,-25.4,-32.1)],.62,0x654b3d,false);
    for(let i=0;i<12;i++){
      const u=(i-5.5)/5.5,xx=3.44+u*6.85,zz=mouthFront.z+(1-Math.sqrt(1-u*u))*3.95,yy=-24.82+.36*Math.sin(u*3.4);
      const slab=.72+s.r()*.33,drop=.92+s.r()*1.40;
      if(i===3||i===8)continue;
      b.box([0x6c503d,0x78563d,0x473529,0x8b6c4a][i%4],xx,yy+.44-drop*.26,zz-1.00,slab,drop,.23,.12,-u*.32,.16*u+(s.r()-.5)*.20);
      b.add(kit.petal,0x5c4431,xx-.10,yy+.41-drop*.73,zz-1.00,slab*.46,.28,.15);
      b.add(kit.petal,0xad9173,xx,yy+.64,zz-.11,.112,.092,.11);
    }
    rod(mouthBack.clone().add(v(-7.5,.32,1.4)),mouthBack.clone().add(v(6.45,-.23,.67)),.31,soot,true);
    porthole(c,kit,v(-3.15,-26.94,-33.23),mouthDir,1.54,0x544f45);
    porthole(c,kit,v(10.1,-26.44,-32.3),v(.46,0,-1).normalize(),1.3,0x544f45);

    // Oversized ribbed elbows crawl over the boiler and connect to separate side tanks.
    const pipes=[
      {p:[v(-4.7,-20.9,-30.2),v(-9.6,-21.32,-31.2),v(-15.2,-19.65,-25.4),v(-17.6,-16.5,-22.1),v(-17.8,-13.4,-22)],r:.91,c:0x939084},
      {p:[v(-23,-20.9,-12.3),v(-26.7,-19.6,-9.1),v(-26.1,-23.6,-3.2),v(-20.4,-30.1,3.6),v(-17.8,-31.9,8.6)],r:1.30,c:0x747b76},
      {p:[v(-15.6,-10.9,8.0),v(-23.1,-11.8,9.1),v(-26.0,-16.4,13.05),v(-25,-22.0,18.8),v(-20.4,-24.7,23.4)],r:1.09,c:0x81685a},
      {p:[v(9.5,-16.9,-23.5),v(14.8,-17.25,-25.7),v(21,-21.50,-18),v(23.6,-22.8,-9.4),v(19.5,-19.8,-6.6)],r:1.02,c:0x8b8174},
      {p:[v(21,-10.2,-1),v(27.5,-10.1,3.6),v(29.5,-17.45,10.15),v(22.15,-22.5,19.2),v(15,-21.3,26.5)],r:1.18,c:0x777f78},
      {p:[v(17.35,-26.15,7.35),v(23.5,-26.2,12.7),v(22.4,-29.4,22.5),v(17.9,-29.15,26.35),v(14.4,-26.3,26.2)],r:.74,c:0x9c7560},
      {p:[v(-8.5,-28,-17),v(-10,-30,-22),v(-12.5,-31,-23),v(-14,-29,-18),v(-12,-24,-14)],r:.86,c:0x657074}
    ];
    for(const pipe of pipes)duct(c,kit,pipe.p,pipe.r,pipe.c);

    for(const side of [-1,1]){
      for(const [i,z] of [-16,1,15,23].entries()){
        const dir=v(side,.0,i%2?.22:-.18).normalize(),p=v(side*(18+(i%2)*3.2),-16.4-(i%3)*5.3,z);
        porthole(c,kit,p,dir,1.46+(i%3)*.51,i%2?0x534b3b:0x252728);
      }
    }
    const homes=[
      {x:-11.8,y:-5.5,z:-9.3,w:5.35,d:4.5,h:3.65,tilt:-.12,turn:-.72,roof:0x916043,wall:0xbcb6a1,door:0x698273,awning:true},
      {x:-16.6,y:-9.6,z:-16.05,w:4.65,d:4.15,h:3.42,tilt:.13,turn:-1.95,roof:0x8e5144,wall:0xc1b59d,chase:1.3},
      {x:-20.4,y:-14.6,z:-.7,w:5.35,d:4.42,h:4.46,tilt:-.138,turn:-1.29,roof:0x776048,wall:0xb1ad9e,awning:true},
      {x:-21.65,y:-24.45,z:-10.6,w:4.45,d:3.15,h:3.15,tilt:.14,turn:-1.21,roof:0x905846,wall:0xc4b8a0,chase:.85},
      {x:-21.65,y:-19.75,z:13.8,w:5.0,d:4.35,h:2.91,tilt:.16,turn:-1.40,roof:0x685550,wall:0xc8bda1},
      {x:12.42,y:-4.65,z:8.91,w:4.77,d:4.05,h:3.32,tilt:.064,turn:1.35,roof:0x93774f,wall:0xc9bb9d,awning:true},
      {x:15.1,y:-10.4,z:-16.1,w:4.42,d:3.8,h:3.53,tilt:-.16,turn:1.95,roof:0xa46448,wall:0xc0b6a3},
      {x:20.75,y:-17.28,z:-2.44,w:4.32,d:3.64,h:3.57,tilt:.12,turn:1.39,roof:0x7e594a,wall:0xc7baa6,awning:true},
      {x:23.08,y:-22.9,z:11.8,w:4.72,d:3.8,h:3.41,tilt:-.12,turn:1.55,roof:0x947245,wall:0xc1ae93},
      {x:4.91,y:-14.1,z:27.1,w:5.38,d:3.77,h:3.78,tilt:.12,turn:-.12,roof:0x80614a,wall:0xc0b097,door:0x7c6b84,chase:1.85},
      {x:-8.4,y:-25.7,z:27.2,w:4.98,d:4.12,h:3.52,tilt:-.13,turn:.1,roof:0x9a5b43,wall:0xc2bda9,awning:true},
      {x:-10.57,y:-4.6,z:22.2,w:4.28,d:3.87,h:3.68,tilt:.08,turn:-.19,roof:0x856d48,wall:0xb3b099,chase:1.5},
      {x:1.6,y:-11.85,z:-26.58,w:4.95,d:3.7,h:2.61,tilt:-.08,turn:Math.PI-.11,roof:0x995744,wall:0xc3b5a1,awning:true},
      {x:5.54,y:-33.2,z:-22,w:4.2,d:3.7,h:2.52,tilt:.11,turn:Math.PI-.37,roof:0x7a583f,wall:0xb8b3a0},
      {x:-9.9,y:-13.2,z:-23.4,w:4.15,d:4.14,h:3.01,tilt:-.16,turn:-2.43,roof:0x865645,wall:0xc4bba4,chase:.73},
      {x:-10.9,y:-20.4,z:-26.8,w:3.45,d:2.61,h:2.71,tilt:.16,turn:2.98,roof:0x78564e,wall:0xcbb796},
      {x:-16.91,y:-25.2,z:24.55,w:3.95,d:3.44,h:2.96,tilt:-.19,turn:-1.1,roof:0x6f6251,wall:0xc0af9b,awning:true}
    ];
    for(const home of homes)cottage(s,kit,home);
    for(const [bx,by,bz] of [[-17.1,-4.25,-4.3],[23.1,-16.6,2.8],[-23.76,-14.4,3.61]]){
      const sign=bx>0?1:-1;
      for(const pz of [-.51,.54])rod(v(bx,by,bz+pz),v(bx+sign*.19,by+1.68,bz+pz),.049,0x806e53);
      rod(v(bx+sign*.19,by+1.76,bz-.58),v(bx+sign*.19,by+1.76,bz+.61),.087,wood);
      for(let k=0;k<24;k++){
        const p=s.r(),y=by+.27+p*1.64,x=bx+sign*(.24+Math.sin(p*9+k*.32)*.18),z=bz+Math.cos(k*2.25)*.55;
        b.add("blob",[0x45694d,0x6d854e,0x859852,0x4f7547][k%4],x,y,z,.20,.19,.19,0,k*.72,.12);
      }
    }
    for(const balcony of [
      {x:-16.3,y:-4.25,z:-5.6,w:4.65,d:5.9,side:-1,door:true},
      {x:-22.45,y:-9.3,z:-14.4,w:4.39,d:5.77,side:-1},
      {x:-25.0,y:-14.4,z:2.0,w:4.25,d:7.0,side:-1,door:true},
      {x:-24.4,y:-20.3,z:15.5,w:3.68,d:6.8,side:-1},
      {x:-17.0,y:-27.15,z:-16.8,w:3.54,d:5.5,side:-1,plants:false,door:true},
      {x:15.09,y:-2.1,z:3.64,w:4.19,d:7.15,side:1,door:true},
      {x:21.0,y:-8.25,z:-7.05,w:4.68,d:7.4,side:1},
      {x:24.2,y:-16.6,z:1.5,w:4.89,d:6.25,side:1,door:true},
      {x:26.12,y:-22.38,z:11.93,w:3.19,d:6.15,side:1},
      {x:14.8,y:-12.82,z:26.2,w:4.35,d:5.95,side:1},
      {x:-12.95,y:-14.25,z:30.55,w:4.99,d:4.43,side:-1,door:true}
    ]){
      const deck=builder(kit);terrace(s,deck,kit,balcony);
      const gallery=deck.b.finish(s.root,"castleGardenTerrace");
      gallery.userData.level=balcony.y;gallery.castShadow=true;finishSurface(s,gallery);
    }
    stair(c,kit,v(-17.8,-4.25,-3.0),v(-20.48,-9.3,-10.22),1.13);
    stair(c,kit,v(-23.48,-14.4,5.24),v(-23.0,-20.3,12.6),.98);
    stair(c,kit,v(15.99,-2.1,.62),v(18.9,-8.25,-3.68),1.12);
    stair(c,kit,v(24.97,-16.6,4.35),v(25.81,-22.38,9.12),.93);
    stair(c,kit,v(-9.5,.016,17.95),v(-15.8,-4.25,21.45),1.01);

    const fittings=b.finish(s.root,"salvagedEngineRoom");finishSurface(s,fittings);
    const belly=new THREE.Group();belly.name="suspendedLowerHull";belly.position.set(0,lowerDeck-25,0);
    const salvaged=s.root.children.slice(start);s.root.add(belly);
    for(const item of salvaged){belly.add(item);item.position.y+=25;}
    s.engineCradle=belly;
    c=builder(kit);({b,cyl,rod}=c);
    // The compact roof continues into the boiler through crooked metal saddles and support trusses.
    for(const side of [-1,1]){
      for(const z of [-9.3,1.4,12.4,19.5]){
        rod(v(side*9.32,-.41,z),v(side*12.0,-5.9,z+.55),.47,0x4d5250);
        rod(v(side*8.96,-.62,z),v(side*7.0,-6.9,z+2.85),.29,0x82674f,true);
        b.box(0x947a57,side*9.18,-.56,z,.82,.49,.61);
      }
      duct(c,kit,[v(side*9,-1.2,-11.9),v(side*11.1,-2.0,-9.8),v(side*12.4,-3.9,2),v(side*12.1,-3.7,16.1),v(side*8.9,-1.2,20.65)],.49,0x7d6b59);
    }
    const mastBase=v(-12.65,-.18,12.75),mastTop=v(-13.43,7.66,13.85);
    rod(mastBase,mastTop,.205,0x675046,true);
    rod(mastTop.clone().add(v(-2.18,-1.15,0)),mastTop.clone().add(v(1.45,-1.17,-.23)),.095,0x9d8363,true);
    b.add(kit.petal,0xa18b69,mastTop.x,mastTop.y+.08,mastTop.z,.26,.27,.26);
    const smoke=[];
    for(const [x,y,z,lean,height,radius] of [[11.8,-10.0,17,5.1,19.1,1.35],[16.75,-11.05,20.95,6.42,21.65,1.08],[5.24,-8.65,24.42,3.6,14,1.8],[-15.23,-8.45,16.6,-2.34,14.15,1.33],[-11.58,-10.36,20,-1.45,14.88,.79],[13.8,-8.7,-13.8,1.35,10.1,.49]]){
      const point=v(x+lean,y+height,z+(lean>0?3.75:2.25));
      const kink=lean>0?1:-1;
      const points=[v(x-2*kink,y-13,z-1),v(x-2.9*kink,y-6,z-2),v(x+.6*kink,y+.5,z),
        v(x+lean*.43,y+height*.35,z+.6),v(x+lean*.22,y+height*.60,z+2.7),point];
      for(const f of [.34,.66,.87]){
        const p=new THREE.CatmullRomCurve3(points).getPointAt(f);
        cyl(0x655a50,p.x,p.y,p.z,radius*2.22,.38,radius*2.22,.04,0,-lean*.026);
      }
      duct(c,kit,points,radius,0x74594d);
      const dir=point.clone().sub(points[points.length-2]).normalize();
      rod(point.clone().addScaledVector(dir,-.28),point.clone().addScaledVector(dir,.18),radius*2.36,0x725b49,true);
      rod(point.clone().addScaledVector(dir,.17),point.clone().addScaledVector(dir,.23),radius*1.86,soot,true);
      smoke.push([point.x+dir.x*.25,point.z+dir.z*.25,point.y+dir.y*.28,radius]);
    }
    // Roof is a single, compact playable deck above the boiler shell. No hidden top deck overlaps it.
    const {half,low,high}=roofBounds;
    for(const side of [-1,1]){
      const x=half*side,z=side<0?low:high;
      b.box(wood,x,-.48,(low+high)*.5,.37,.81,high-low);
      b.box(brass,x,-.094,(low+high)*.5,.19,.061,high-low+.03);
      b.box(wood,0,-.48,z,half*2,.81,.29);
      rail(c,kit,v(x,.0,low),v(x,.0,high),1.03,true);
      const fromZ=side<0?low:high;
      rail(c,kit,v(-half,.0,fromZ),v(half,.0,fromZ),1.03,true);
      for(const zz of [-10.1,2.8,18.1]){
        cyl(iron,x-side*.39,.78,zz,.071,1.53);
        cyl(brass,x-side*.39,1.51,zz,.34,.1);
        b.box(gold,x-side*.39,1.33,zz,.232,.287,.227);
        b.add(kit.cone,0xa57652,x-side*.39,1.64,zz,.35,.151,.35);
      }
      for(const z0 of [-11.15,20.73])garden(c,kit,s,side*(half-.72),.0,z0,.72,.68,[0xcf9967,0xf0c795,0xc7a1c2]);
    }
    const hardware=b.finish(s.root,"walkingCastleHullAndRoofline");finishSurface(s,hardware);hardware.castShadow=true;
    return smoke;
  }
  function hoops(s,kit,supports){
    const {b,cyl,rod}=builder(kit);
    for(const [z,dir] of supports){
      const base=z-dir*2.4;
      b.box(iron,0,.09,base,1.2,.18,1.04);b.box(brass,0,.19,base,.98,.10,.78);
      for(const x of [-.26,.26]){
        rod(v(x,.19,base),v(x,3.42,base+dir*.48),.15,patina);
        rod(v(x,3.42,base+dir*.48),v(x,3.5,z-dir*.08),.14,iron);
        rod(v(x,1.75,base+dir*.20),v(x,3.46,z-dir*.43),.097,copper);
      }
      b.box(wood,0,3.50,z,1.90,1.08,.113);
      b.box(cream,0,3.50,z+dir*.061,1.72,.90,.012);
      for(const side of [-1,1]){
        b.box(brass,0,3.50+side*.53,z+dir*.065,1.93,.062,.052);
        b.box(brass,side*.94,3.50,z+dir*.065,.061,1.1,.052);
        b.box(0x819081,side*.285,3.25,z+dir*.073,.034,.344,.016);
        b.box(0x819081,0,3.25+side*.17,z+dir*.073,.59,.034,.016);
      }
      cyl(copper,0,2.0,base,.80,.15,.69);
    }
    const frame=b.finish(s.root,"castleBasketBackboards");frame.castShadow=true;
  }
  function gears(s,kit){
    const mounts=[];
    for(const side of [-1,1])for(const [k,z] of [-17.2,3.8,18.8].entries()){
      const axle=new THREE.Group();axle.position.set(side*(k===1?23.3:18.4),lowerDeck-29.55-(k%2)*1.1,z);axle.rotation.y=side*Math.PI/2;s.root.add(axle);
      const gear=new THREE.Group();gear.name="castleDriveGear";axle.add(gear);
      const {b,cyl,rod}=builder(kit),radius=2.14+(k%2)*.28;
      cyl(0x684438,0,0,0,radius*1.82,.34,radius*1.82,Math.PI/2);
      cyl(brass,0,0,.20,radius*1.69,.12,radius*1.69,Math.PI/2);
      cyl(iron,0,0,.28,radius*1.34,.10,radius*1.34,Math.PI/2);
      cyl(copper,0,0,.47,.92,.44,.92,Math.PI/2);
      for(let j=0;j<16;j++){
        const a=j/16*tau;
        b.box(j%2?copper:brass,Math.sin(a)*radius*.94,Math.cos(a)*radius*.94,.015,.34,.41,.43,0,0,-a);
        if(j%2===0){
          rod(v(0,0,.37),v(Math.sin(a)*radius*.73,Math.cos(a)*radius*.73,.34),.14,copper);
          b.add("blob",brass,Math.sin(a)*radius*.73,Math.cos(a)*radius*.73,.445,.09,.09,.12);
        }
      }
      b.finish(gear,"cogTeethAndSpokes");mounts.push({gear,direction:(k%2?1:-1)*side,offset:k*.56});
    }
    return mounts;
  }
  function makeLegs(s,kit){
    const segments=[];
    for(const side of [-1,1])for(const [i,z] of [-14.2,15.5].entries()){
      const group=new THREE.Group();group.name="walkingCastleLeg";s.root.add(group);
      const upper=builder(kit),lower=builder(kit),shoe=builder(kit);
      const f=shoe.b;
      for(const [part,code] of [[upper,0],[lower,1]]){
        const col=code?0x4d5b5e:0x514b43;
        part.cyl(col,0,0,0,code?1.19:1.8,.89,code?1.31:1.92);
        part.b.box(code?0x795b46:0x77746a,0,0,-.16,code?.75:1.25,.74,code?1.32:1.71);
        for(const n of [-1,1]){
          part.cyl(brass,n*(code?.51:.76),0,.04,.26,.70,.26);
          for(const y of [-.33,-.16,.10,.36])part.b.box(n>0?copper:0x8e8a73,0,y,0,code?1.19:1.72,.033,code?1.42:1.94);
        }
      }
      f.add("blob",0x534a40,0,-.045,.08,1.03,.41,.91);
      f.add("blob",0x7f6752,0,.033,.055,.88,.27,.69);
      const joints=[[-.65,-.38,-1.18,-1.92],[.03,-.71,.09,-2.35],[.69,-.43,1.29,-1.76]];
      for(const [x,z,ex,ez] of joints){
        const base=v(x,-.18,z),knuckle=v(ex*.81,-.24,ez*.68),tip=v(ex,-.40,ez);
        shoe.rod(base,knuckle,.49,0x624c40,true);
        shoe.rod(knuckle,tip,.30,0x4a4036,true);
        f.add(kit.petal,0xb09672,tip.x,tip.y,tip.z,.195,.126,.29);
        f.add("blob",0x91785b,knuckle.x,knuckle.y+.1,knuckle.z,.295,.224,.255);
      }
      shoe.rod(v(.17,-.22,.35),v(.64,-.41,1.24),.31,0x52473b,true);
      shoe.cyl(0xa48461,0,.23,.04,.80,.23,.92);
      const top=upper.b.finish(group,"upperStrut"),shin=lower.b.finish(group,"lowerStrut"),foot=shoe.b.finish(group,"clawFoot");
      const hinge=builder(kit);
      hinge.cyl(iron,0,0,0,1.91,.69,1.91,0,0,Math.PI/2);
      hinge.cyl(copper,side*.40,0,0,1.83,.22,1.83,0,0,Math.PI/2);
      hinge.cyl(brass,side*.53,0,0,1.52,.095,1.52,0,0,Math.PI/2);
      hinge.cyl(0x4b4f49,side*.60,0,0,1.29,.12,1.29,0,0,Math.PI/2);
      hinge.cyl(copper,side*.70,0,0,.49,.23,.49,0,0,Math.PI/2);
      for(let bolt=0;bolt<8;bolt++){
        const a=bolt/8*tau;
        hinge.b.add("blob",brass,side*.689,Math.sin(a)*.59,Math.cos(a)*.59,.085,.082,.09);
      }
      const joint=hinge.b.finish(group,"kneeJoint");
      const piston=mesh(group,new THREE.CylinderGeometry(.23,.28,1,9),new THREE.MeshLambertMaterial({color:0x8f735d}),"hydraulicPiston");
      segments.push({top,shin,foot,joint,piston,hip:v(side*(11.4+i*.58),lowerDeck-32.2,z),side,z,phase:(side<0?[0,.26]:[.53,.78])[i]});
    }
    return segments;
  }
  const segmentDir=new THREE.Vector3(),toFoot=new THREE.Vector3(),fold=new THREE.Vector3();
  const ankle=new THREE.Vector3(),knee=new THREE.Vector3(),anchorA=new THREE.Vector3(),anchorB=new THREE.Vector3();
  function aimBetween(object,a,b){
    segmentDir.subVectors(b,a);const length=segmentDir.length();
    object.position.copy(a).lerp(b,.5);object.quaternion.setFromUnitVectors(axisY,segmentDir.multiplyScalar(1/length));object.scale.y=length;
  }
  function poseLeg(leg,t){
    const p=wrap(t/stepTime+leg.phase,1);let lift=0,z;
    if(p<stance)z=stride*(p/stance-.5);
    else{
      const swing=(p-stance)/(1-stance),u=swing*swing*(3-2*swing);
      z=stride*(.5-u);lift=Math.sin(swing*Math.PI)**1.6*(leg.z>0?1.62:2.05);
    }
    // During stance, the foot moves at grass speed and stays at the contact plane.
    ankle.set(leg.side*(15.25+.17*lift),groundY+.45+lift,leg.z+z);
    leg.hip.y=lowerDeck-32.2+.23*Math.sin((p-.10)*tau);
    toFoot.subVectors(ankle,leg.hip);const distance=toFoot.length();toFoot.divideScalar(distance);
    fold.set(leg.side*.78,.18,.9).addScaledVector(toFoot,-fold.dot(toFoot)).normalize();
    const upper=5.85,lower=6.05,along=(upper*upper-lower*lower+distance*distance)/(2*distance);
    knee.copy(leg.hip).addScaledVector(toFoot,along).addScaledVector(fold,Math.sqrt(Math.max(0,upper*upper-along*along)));
    aimBetween(leg.top,leg.hip,knee);aimBetween(leg.shin,knee,ankle);
    anchorA.copy(leg.hip).lerp(knee,.44);anchorA.x+=leg.side*.68;
    anchorB.copy(knee).lerp(ankle,.43);anchorB.x+=leg.side*.46;
    aimBetween(leg.piston,anchorA,anchorB);
    leg.joint.position.copy(knee);leg.joint.rotation.x=z*.075;
    leg.foot.position.copy(ankle);
    if(leg.dust){
      const age=p/.16,visible=age<1;
      leg.dust.visible=visible;
      if(visible){
        leg.dust.position.set(ankle.x+leg.side*age*.45,groundY+.13+age*.7,ankle.z+.48+age*.67);
        leg.dust.scale.set(.91+age*2.18,.39+age*1.2,1);
        leg.dust.material.opacity=Math.sin(age*Math.PI)*.31;
      }
    }
    leg.foot.rotation.set(lift*.10,leg.side*.20,0);
  }
  function flagsAndSteam(s,kit,stacks){
    const flags=[];
    const {b,cyl}=builder(kit);
    for(const [i,[x,y,z]] of [[-9.4,.05,-12.1],[9.4,.05,21.4],[-18.02,-9.19,-13.3],[-16.7,-4.2,-4.2],[16.03,-2.03,4.22]].entries()){
      const mountY=y+(i>1?lowerDeck:0);
      cyl(wood,x,mountY+1.23,z,.08,2.46);b.add("blob",brass,x,mountY+2.42,z,.11,.14,.11);
      const g=new THREE.PlaneGeometry(1.74,.74,10,4);g.translate(.85,.0,0);
      const cloth=mesh(s.root,g,new THREE.MeshLambertMaterial({color:[0xb25353,0x3a8b8e,0xe4b46b,0x74638d,0xad6450][i],side:THREE.DoubleSide}),"windPennant");
      cloth.position.set(x,mountY+1.91,z);cloth.rotation.y=-.34;flags.push({cloth,phase:i*1.8});
    }
    b.finish(s.root,"castleFlagMasts");
    return {flags,exhaust:chimneyPlumes(s,stacks)};
  }
  function update(s){
    const castle=s.castle,t=s.time;
    if(!castle)return;
    const travelled=t*travelSpeed;
    for(const {tile,origin} of castle.tiles)tile.position.z=wrap(origin+travelled+section*1.5,section*3)-section*1.5;
    for(const leg of castle.legs)poseLeg(leg,t);
    for(const {gear,direction,offset} of castle.gears)gear.rotation.z=t*.98*direction+offset;

    castle.exhaust(t);castle.propeller.rotation.z=t*3.43;
    const dt=Math.max(0,Math.min(.10,t-castle.lastTime));castle.lastTime=t;
    // Foot loading drives separate damped oscillators. The roof and both hoop anchors remain level.
    for(const part of s.sprung){
      let target=0;
      for(const leg of castle.legs){
        const phase=wrap(t/stepTime+leg.phase,1);
        target+=leg.side*Math.exp(-phase*13)*(leg.z<0?1:.71);
      }
      target=target*.023+.008*Math.sin(t*1.61+part.phase);
      for(let n=0;n<3;n++){
        const k=part.stiffness;
        part.velocity+=(k*(target-part.angle)-1.08*Math.sqrt(k)*part.velocity)*dt/3;
        part.angle+=part.velocity*dt/3;
      }
      part.object.rotation.z=part.rest+part.angle;
    }
    const weight=castle.legs.reduce((sum,leg)=>sum+leg.side*Math.cos(tau*wrap(t/stepTime+leg.phase,1))*(leg.z<0?1:.58),0);
    s.engineCradle.rotation.z=.010*weight;
    s.engineCradle.position.y=lowerDeck-25-.16*Math.cos(t/stepTime*tau*2);
    visit(s,t);
    for(const {cloth,phase} of castle.flags){
      const p=cloth.geometry.attributes.position;
      for(let i=0;i<p.count;i++){
        const x=p.getX(i);p.setZ(i,x*.21*Math.sin(t*4.3-x*4.2+phase)+x*.065*Math.sin(t*7.1-x*5.8));
      }
      p.needsUpdate=true;cloth.geometry.computeVertexNormals();
    }
    castle.distance=travelled;
  }
  function makeCourtDeck(s,texture){
    const {half,low,high}=roofBounds,depth=high-low;
    const geo=new THREE.PlaneGeometry(half*2,depth);geo.rotateX(-Math.PI/2);geo.translate(0,0,(low+high)*.5);
    const p=geo.attributes.position,uv=geo.attributes.uv;
    for(let i=0;i<p.count;i++)uv.setXY(i,(p.getX(i)+16)/32,1-(p.getZ(i)-COURT.floorMinZ)/(COURT.floorMaxZ-COURT.floorMinZ));
    const mat=new THREE.MeshStandardMaterial({map:texture,roughness:.81,metalness:.025});
    const deck=mesh(s.root,geo,mat,"castleRoofCourt");deck.receiveShadow=true;
  }
  function build(s,batch,supports,deckTexture){
    const kit=primitives(batch);
    const tiles=makeTerrain(s,kit),steamMap=atmosphere(s);
    s.sprung=[];
    s.reflection=window.AIBACharacterShading?.getVenueEnv("flowerCourt");
    s.atlas=new THREE.TextureLoader().load("assets/castle/salvaged-surfaces.webp");
    s.atlas.anisotropy=Math.min(8,renderer.capabilities.getMaxAnisotropy());
    const stacks=makeHull(s,kit);upperWorks(s,kit);
    sternWing(s,kit,-1);sternWing(s,kit,1);
    makeCourtDeck(s,deckTexture);hoops(s,kit,supports);
    const legs=makeLegs(s,kit);
    for(const leg of legs){
      leg.dust=new THREE.Sprite(new THREE.SpriteMaterial({map:steamMap,color:0xc2ad6f,depthWrite:false,opacity:0}));
      leg.dust.name="stepDust";s.root.add(leg.dust);
    }
    s.castle={tiles,legs,gears:gears(s,kit),...flagsAndSteam(s,kit,stacks),propeller:sternPropeller(s,kit),visitor:turnipVisitor(s,kit),lastTime:s.time,distance:0};
    kit.dispose();update(s);
  }
  function overview(pos,look,aspect,time=0){
    const scale=aspect<1?Math.min(1.8,1+(1-aspect)*.98):1;
    const azimuth=.94+Math.sin(time*.079)*.36;
    pos.set(-Math.cos(azimuth)*83*scale,-44.0+3.0*scale,COURT.midZ-Math.sin(azimuth)*98*scale);
    look.set(0,-30.7,0);
  }
  function intro(endPos,endLook,done){
    if(matchMedia("(prefers-reduced-motion: reduce)").matches){glideTo(endPos,endLook,1.15,done);return;}
    const start=new THREE.Vector3(),focus=new THREE.Vector3();
    overview(start,focus,camera.aspect);
    const arc=new THREE.CatmullRomCurve3([start,v(-45,23,-16),v(-21,18,2),v(-4.1,8.5,Math.max(5,endPos.z+5.4)),endPos.clone()]);
    rig.pos.copy(start);rig.look.copy(focus);camSnap=true;G.moving=true;G.glideCam=true;
    tween(4.2,k=>{
      if(currentScenePreset!=="walkingCastle"||G.state!=="cinematic")return;
      arc.getPoint(k,rig.pos);rig.look.copy(focus).lerp(endLook,smooth(k,.18,1));
    },()=>{
      if(currentScenePreset!=="walkingCastle"||G.state!=="cinematic")return;
      G.moving=false;G.glideCam=false;done();
    });
  }
  global.AIBAWalkingCastle=Object.freeze({build,update,overview,intro});
})(window);
