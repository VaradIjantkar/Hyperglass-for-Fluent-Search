import fs from "node:fs";
const W=864,H=424,L=W*H,frames=fs.readFileSync("frames.bgra");
const hist=new Map();
for(let i=0;i<frames.length;i+=16){
 const key=(frames[i]>>2)|((frames[i+1]>>2)<<6)|((frames[i+2]>>2)<<12);
 hist.set(key,(hist.get(key)||0)+1);
}
function box(a){
 let sum=0,mean=[0,0,0],v=[0,0,0];
 for(const c of a){sum+=c[3];for(let k=0;k<3;k++){mean[k]+=c[k]*c[3];v[k]+=c[k]*c[k]*c[3]}}
 mean=mean.map(x=>x/sum);
 v=v.map((x,k)=>(x/sum-mean[k]*mean[k])*[1,1.45,0.85][k]);
 let s=Math.max(...v);
 return {a,mean,weight:a.length>1?s*sum**.64:0,k:v.indexOf(s),sum};
}
let boxes=[box([...hist].map(([key,n])=>[(key>>12)*4+1.5,((key>>6)&63)*4+1.5,(key&63)*4+1.5,Math.sqrt(n)]))];
while(boxes.length<250){
 boxes.sort((a,b)=>a.weight-b.weight);let {a,k,sum}=boxes.pop();
 a.sort((a,b)=>a[k]-b[k]);let w=0,j=0;while(w<sum/2&&j<a.length-1)w+=a[j++][3];
 boxes.push(box(a.slice(0,j)),box(a.slice(j)));
}
const pal=boxes.map(b=>b.mean.map(Math.round)).concat([[255,255,255],[199,220,237],[136,222,255],[252,196,110],[219,185,250],[25,48,69]]);
const table=new Uint8Array(262144);
for(let x=0;x<table.length;x++){
 const r=(x>>12)*4+1.5,g=((x>>6)&63)*4+1.5,b=(x&63)*4+1.5;
 let min=1e9;
 for(let i=0;i<256;i++){let c=pal[i],d=(r-c[0])**2+1.45*(g-c[1])**2+.85*(b-c[2])**2;
 if(d<min){min=d;table[x]=i}}
}
const u=n=>[n&255,n>>8],str=s=>[...Buffer.from(s)];
const blocks=[Buffer.from([...str("GIF89a"),...u(W),...u(H),247,0,0,...pal.flat(),33,255,11,...str("NETSCAPE2.0"),3,1,0,0,0])];
function encode(pixels){
 const dict=new Map();let next=258,sz=9,curr=0,used=0,bytes=[];
 function put(x){ curr|=x<<used;used+=sz;while(used>=8){bytes.push(curr&255);curr>>>=8;used-=8}}
 put(256);let prev=pixels[0];
 for(let i=1;i<L;i++){
  const v=pixels[i],key=prev*256+v,code=dict.get(key);
  if(code!==undefined){prev=code;continue}
  put(prev);
  if(next==1<<sz&&sz<12)sz++;
  if(next<4096)dict.set(key,next++);
  else{put(256);sz=9;next=258;dict.clear()}
  prev=v;
 }
 put(prev);if(next==1<<sz&&sz<12)sz++;put(257);if(used)bytes.push(curr);
 let b=[33,249,4,4,4,0,0,0,44,0,0,0,0,...u(W),...u(H),0,8];
 for(let j=0;j<bytes.length;j+=255)b.push(Math.min(255,bytes.length-j),...bytes.slice(j,j+255));
 b.push(0);return Buffer.from(b)
}
const pix=new Uint8Array(L);
for(let f=0;f<100;f++){
 for(let j=0;j<L;j++){const i=(f*L+j)*4;pix[j]=table[(frames[i]>>2)|((frames[i+1]>>2)<<6)|((frames[i+2]>>2)<<12)];}
 blocks.push(encode(pix))
}
fs.writeFileSync(process.argv[2],Buffer.concat([...blocks,Buffer.from([59])]));