const http=require('http'),crypto=require('crypto'),cp=require('child_process');
const server=http.createServer();
let pass=new Set;
let palette=['#ffffffff'];
server.on('request',(req,res)=>{
 if(req.url!='/api/v1/parameter/by-id/406'){res.writeHead(404);res.end();return}
 if(req.method==='GET'){res.end(JSON.stringify({palette}));return}
 let text='';req.on('data',c=>text+=c);req.on('end',()=>{
  let body=JSON.parse(text);
  if(req.method==='PUT'&&Object.keys(body).join()==='palette'&&body.palette.join()==='#112233ff,#44556688'){
   pass.add('preset');palette=body.palette;
  }
  res.writeHead(204);res.end();
 })
});
server.on('upgrade',(req,s)=>{
 const key=crypto.createHash('sha1').update(req.headers['sec-websocket-key']+'258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64');
 s.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: '+key+'\r\n\r\n');
 const send=obj=>{let b=Buffer.from(JSON.stringify(obj)); s.write(Buffer.concat([Buffer.from(b.length<126?[129,b.length]:[129,126,b.length>>8,b.length&255]),b]))};
 const board=id=>({id,name:{value:id===1?'Mock':'Test',id:1000+id},selected:{id:2000+id,value:false},dashboard:Object.fromEntries(Array.from({length:8},(_,i)=>['Link '+(i+1),{id:id*10+i,value:0.25}]))});
 const layer={...board(10),video:{effects:[{id:500,name:"Colorize",params:{Color:{id:406,valuetype:"ParamColor",value:"#ffffffff",palette},Mode:{id:407,valuetype:"ParamChoice",value:"Palette",options:["Color","Palette"]}}}]},color:{id:405,valuetype:"ParamColor",value:"#ffffffff",palette:["#ff0000ff","#00ff00ff"]},opacity:{id:403,valuetype:"ParamRange",value:0,min:-10,max:10},bypassed:{id:404,valuetype:"ParamBoolean",value:false},clips:[{...board(30),connected:{id:402,valuetype:"ParamState",value:"Disconnected"}}]};
 send({...board(1),layers:[layer],columns:[]});
 let all=Buffer.alloc(0);
 s.on('error',()=>{});
 s.on('data',chunk=>{
  all=Buffer.concat([all,chunk]);
  while(all.length>=6){
   let n=all[1]&127,offset=n===126?4:2;
   if(offset===4)n=all.readUInt16BE(2);
   if(all.length<offset+4+n)return;
   let key=all.subarray(offset,offset+4),payload=all.subarray(offset+4,offset+4+n),type=all[0]&15;
   all=all.subarray(offset+4+n);
   if(type!==1)continue;
   for(let i=0;i<n;i++)payload[i]^=key[i%4];
   const m=JSON.parse(payload);
   if(m.action==='set'){if(m.parameter.endsWith('/405')&&m.value==='#ff0000ff')pass.add('wheel');if(m.parameter.endsWith('/405')&&m.value==='#00ff00ff')pass.add('palette');if(m.parameter.endsWith('/403')&&m.value===10)pass.add('slider');if(m.parameter.endsWith('/403')&&m.value===5)pass.add('scaled');if(m.parameter.endsWith('/404')&&m.value===true)pass.add('button');console.log(m);if(m.value===.5)pass.add(m.parameter);if(m.value===1)pass.add('M'+m.parameter);}
   if(m.action==='trigger'){console.log(m);if(pass.has('trigger')||m.parameter!=='/composition/clips/by-id/30/connect')process.exit(1);pass.add('trigger');setTimeout(()=>send({...board(2),name:{value:'Autre composition',id:9876},layers:[board(20)],columns:[]}),180);}
   if(m.action==='subscribe'&&m.parameter.endsWith('/2030')&&pass.has('select'))send({type:'parameter_update',id:2030,value:true});
   if(m.action==='subscribe'&&m.parameter.endsWith('/2010')){send({type:'parameter_update',id:2010,value:true});setTimeout(()=>pass.add('select'),100);}
  }
 });
});
server.listen(0,'127.0.0.1',()=>{
 let proc=cp.spawn('./Mock.exe',[String(server.address().port)],{stdio:'inherit',windowsHide:true});
 proc.on('exit',code=>process.exit(pass.has('/parameter/by-id/10')&&pass.has('/parameter/by-id/100')&&[11,12,13,101,102,103].every(id=>pass.has('M/parameter/by-id/'+id))&&['button','scaled','trigger','palette','slider','preset','wheel'].every(k=>pass.has(k))&&code===0?0:1));
});







