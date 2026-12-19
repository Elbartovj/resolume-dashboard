const http=require('http'),crypto=require('crypto'),cp=require('child_process');
const server=http.createServer();
let pass=new Set;
server.on('upgrade',(req,s)=>{
 const key=crypto.createHash('sha1').update(req.headers['sec-websocket-key']+'258EAFA5-E914-47DA-95CA-C5AB0DC85B11').digest('base64');
 s.write('HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: '+key+'\r\n\r\n');
 const send=obj=>{let b=Buffer.from(JSON.stringify(obj)); s.write(Buffer.concat([Buffer.from(b.length<126?[129,b.length]:[129,126,b.length>>8,b.length&255]),b]))};
 const board=id=>({id,name:{value:id===1?'Mock':'Test',id:1000+id},selected:{id:2000+id,value:false},dashboard:Object.fromEntries(Array.from({length:8},(_,i)=>['Link '+(i+1),{id:id*10+i,value:0.25}]))});
 send({...board(1),layers:[board(10)],columns:[]});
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
   if(m.action==='set'){if(m.parameter==='/parameter/by-id/10')setTimeout(()=>send({...board(2),name:{value:'Autre composition',id:9876},layers:[board(20)],columns:[]}),1100);console.log(m);if(m.value===.5)pass.add(m.parameter);if(m.value===1)pass.add('M'+m.parameter);}
   if(m.action==='subscribe'&&m.parameter.endsWith('/2010'))send({type:'parameter_update',id:2010,value:true});
  }
 });
});
server.listen(0,'127.0.0.1',()=>{
 let proc=cp.spawn('./Mock.exe',[String(server.address().port)],{stdio:'inherit',windowsHide:true});
 proc.on('exit',code=>process.exit(pass.has('/parameter/by-id/10')&&pass.has('/parameter/by-id/100')&&[11,12,13,101,102,103].every(id=>pass.has('M/parameter/by-id/'+id))&&code===0?0:1));
});



