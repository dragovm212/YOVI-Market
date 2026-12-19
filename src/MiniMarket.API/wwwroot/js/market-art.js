(() => {
document.body.insertAdjacentHTML('afterbegin',"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"0\" height=\"0\" style=\"position:absolute\" aria-hidden=\"true\">\n<defs id=\"defs\">\n<linearGradient id=\"sheen\"><stop stop-opacity=\".28\"/><stop offset=\".17\" stop-color=\"#fff\" stop-opacity=\".05\"/><stop offset=\".28\" stop-color=\"#fff\" stop-opacity=\".36\"/><stop offset=\".5\" stop-color=\"#fff\" stop-opacity=\".03\"/><stop offset=\".77\" stop-opacity=\".03\"/><stop offset=\".96\" stop-opacity=\".26\"/><stop offset=\"1\" stop-color=\"#fff\" stop-opacity=\".4\"/></linearGradient>\n<linearGradient id=\"metal\"><stop stop-color=\"#80888e\"/><stop offset=\".22\" stop-color=\"#fff\"/><stop offset=\".59\" stop-color=\"#cccfd0\"/><stop offset=\".82\" stop-color=\"#888e92\"/><stop offset=\"1\" stop-color=\"#e5e9ef\"/></linearGradient>\n<linearGradient id=\"loaf\" x2=\".3\" y2=\"1\"><stop stop-color=\"#ffe799\"/><stop offset=\".53\" stop-color=\"#f4ab48\"/><stop offset=\".85\" stop-color=\"#cb6618\"/><stop offset=\"1\" stop-color=\"#98451a\"/></linearGradient>\n<linearGradient id=\"egg\" x2=\".66\" y2=\"1\"><stop stop-color=\"#fff6ed\"/><stop offset=\".45\" stop-color=\"#e8ad79\"/><stop offset=\"1\" stop-color=\"#ac5222\"/></linearGradient>\n<radialGradient id=\"red\" cx=\".33\" cy=\".29\" r=\".74\"><stop stop-color=\"#ff9b50\"/><stop offset=\".48\" stop-color=\"#f63618\"/><stop offset=\"1\" stop-color=\"#a20912\"/></radialGradient>\n<symbol id=\"yapeMark\" viewBox=\"0 0 100 83\">\n <g transform=\"rotate(-9 51 17)\"><path fill=\"#0bdecd\" d=\"M42 3h23a8 8 0 018 8v10a8 8 0 01-8 8H55l-9 6 1-6h-5a8 8 0 01-8-8V11a8 8 0 018-8Z\"/>\n <path stroke=\"#fff\" stroke-width=\"3.2\" stroke-linecap=\"round\" fill=\"none\" d=\"M54 11c-3-3-10-1-9 3 1 3 9 1 9 5 0 4-7 5-10 2M63 9l-5 14\"/></g>\n <g transform=\"rotate(-10 50 52) skewX(-6) translate(5 0)\" fill=\"none\" stroke=\"currentColor\" stroke-width=\"4.8\" stroke-linecap=\"round\" stroke-linejoin=\"round\">\n <path d=\"M8 46C13 34 17 39 13 49c-5 14 8 12 15-8l-7 25c-3 12-16 8-11 2 3-4 17-8 22-16M47 45c-7-11-18 5-14 12 4 6 11-3 15-15-7 19-1 19 6 10M59 40l-9 32M57 50c12-21 18-8 12 4-3 6-9 7-12 3M58 57c7 6 32-6 30-14-2-8-14 3-12 12 2 8 13 5 18-2\"/>\n </g>\n</symbol>\n<symbol id=\"plinMark\" viewBox=\"0 0 100 67\">\n <g fill=\"none\" stroke=\"white\" stroke-width=\"8.2\" stroke-linecap=\"round\">\n <path d=\"M12 59V32a11 11 0 1111 11c-4 0-8-2-10-6M45 10v28q0 6 4 6M59 22v21M72 43V31a9 9 0 0118 0v12\"/>\n </g><circle cx=\"59\" cy=\"10\" r=\"5\" fill=\"#ff3c91\"/>\n</symbol>\n</defs></svg>");
const $=id=>document.getElementById(id), $$=s=>Array.from(document.querySelectorAll(s));
const icons={
 cart:'M2 3h3l3 13h11l3-9H6 M10 20a1 1 0 1 1-2 0 1 1 0 0 1 2 0M20 20a1 1 0 1 1-2 0 1 1 0 0 1 2 0',
 chart:'M3 3v18h18M7 15l5-6 3 3 6-7M16 5h5v5',
 ticket:'M5 3l3 2 4-2 4 2 3-2v18l-3-2-4 2-4-2-3 2zM9 10h6m-6 4h5',
 monitor:'M4 4h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2zm8 14v3m-4 0h8',
 lock:'M6 10h12q2 0 2 2v8q0 2-2 2H6q-2 0-2-2v-8q0-2 2-2z M7 10V7a5 5 0 0 1 10 0v3m-5 4v3',
 search:'M18 10.5a7.5 7.5 0 1 1-15 0 7.5 7.5 0 1 1 15 0zM16 16l5.5 5.5',
 barcode:'M2 8V5h3M19 5h3v3M2 16v3h3m14 0h3v-3M6 9v6m3-6v6m4-6v6m2-6v6m3-6v6',
 trash:'M3 6h18M9 6V3h6v3M6 6l1 15h10l1-15m-8 4v7m4-7v7',
 pause:'M9 6v12M15 6v12',play:'M6 4l13 8-13 8z', close:'M6 6l12 12M18 6L6 18',plus:'M12 5v14M5 12h14',minus:'M5 12h14',down:'M6 9l6 6 6-6',left:'M15 6l-6 6 6 6',right:'M9 6l6 6-6 6',arrow:'M3 12h17m-6-6 6 6-6 6',
 back:'M22 5H9l-7 7 7 7h13z M12 10l5 5m0-5-5 5', check:'M4 13l5 5L20 6',
 grid:'M3 3h7v7H3zM14 3h7v7h-7zM3 14h7v7H3zM14 14h7v7h-7z',
 star:'M12 2l3 6.5 7 1-5 5 1 7-6-3.5-6 3.5 1-7-5-5 7-1z',
 bottle:'M9 3h6m-5 0v4l-3 4v9q0 2 2 2h6q2 0 2-2v-9l-3-4V3M7 12h10M7 18h10',
 basket:'M2 10h20l-3 10H5zM6 10l5-7m7 7-5-7M9 13l.5 4m5.5-4-.5 4',
 bread:'M5 20V11C-1 8 4 3 9 4q3-2 6 0c5-1 10 4 4 7v9zM9 8h.01M12 14h.01M15 8h.01',
 milk:'M5 7l3-5h8l3 5v14H5z M5 7h14 M13 7v14m3-19-3 5M8 11h2m-2 3h2',
 cookie:'M20 12q-5 0-5-5-4 0-4-5a10 10 0 1 0 11 10zM8 8h.1M7 14h.1M12 17h.1M13 12h.1',
 apple:'M12 8C3 2 0 13 7 21q2 2 5 0 3 2 5 0c7-8 4-19-5-13zM12 8c0-4 2-6 6-6-1 4-3 5-6 6zM12 8l-3-5',
 clean:'M3 14l5-2 2-6 2 6 5 2-5 2-2 6-2-6zM18 2v6m-3-3h6M20 17v4m-2-2h4',
 cash:'M2 5h20v14H2zM15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0M5.5 12h.1m12.8 0h.1',
 card:'M4 5h16q2 0 2 2v10q0 2-2 2H4q-2 0-2-2V7q0-2 2-2zM2 10h20M6 15h4',
 mix:'M10 3a9 9 0 1 0 11 11H10zM14 2v8h8a10 10 0 0 0-8-8z',
 user:'M3 21c0-9 15-9 15 0M14 7a4 4 0 1 1-8 0 4 4 0 1 1 8 0m6 3v6m-3-3h6',
 wallet:'M20 8H5q-4-1-1-4l13-2v6M3 6v13q0 2 2 2h15V8M21 12h-6v5h6z',
 time:'M22 12a10 10 0 1 0-20 0 10 10 0 1 0 20 0M12 6v6l4 2',
 heart:'M12 21L3 12C-1 6 7 0 12 7c5-7 13-1 9 5z',
 leaf:'M4 18C1 6 14 6 21 2c2 16-6 21-17 16zM2 22l13-12'
};
function ic(name){return '<svg class="ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="'+icons[name]+'"/></svg>'}
function mark(k){return '<svg viewBox="0 0 100 '+(k===1?83:67)+'" class="paymark" aria-hidden="true"><use href="#'+(k===1?'yape':'plin')+'Mark"/></svg>'}
$$('[data-icon]').forEach(e=>e.innerHTML=ic(e.dataset.icon));
const r=(x,y,w,h,c,b=0)=>'<rect x="'+x+'" y="'+y+'" width="'+w+'" height="'+h+'" rx="'+b+'" fill="'+c+'"/>',
p=(d,c)=>'<path d="'+d+'" fill="'+c+'"/>',
e=(x,y,w,h,c)=>'<ellipse cx="'+x+'" cy="'+y+'" rx="'+w+'" ry="'+h+'" fill="'+c+'"/>',
t=(x,y,m,c,s,style='')=>'<text x="'+x+'" y="'+y+'" text-anchor="middle" fill="'+c+'" font-family="Arial Black,Arial" font-size="'+s+'" font-weight="900" style="'+style+'">'+m+'</text>',
shade='url(#sheen)',metal='url(#metal)',gold='url(#loaf)',rust='url(#egg)';
function bottle(c,cap,label,ink,brand,sz,more,style=''){
 const body='M44 10h12v9c0 8 11 11 11 22v18q-6 13 0 25v7q-2 9-17 5-15 4-17-5v-7q6-12 0-25V41c0-11 11-14 11-22z';
 return p(body,c)+p('M34 37q16-4 32 0v3H34zM36 68q14 3 28 0v3H36zM34 88q16 6 32 0v5H34z','#ffffff38')+r(32.5,40,35,23,label,2)+r(41.3,3,17.4,9,cap,2)+r(41,13,18,2,cap,1)+t(50,54,brand,ink,sz,style)+t(50,59,more,ink,3.1)+p(body,shade)+r(42,3,16,9,shade,1)+p('M44 25q-10 9-7 13l3-2 6-11','#ffffff91')
}
function can(c,band,brand,ink,sz,h=70){
 let y=94-h,w=h<50?72:49,x=50-w/2;
 return r(x,y,w,h,c,4)+r(x,y+6,w,h-11,band,2)+r(x-1,y,w+2,4,metal,2)+r(x-1,90,w+2,4,metal,2)+e(50,y,w/2,3,'#c6ced1')+e(50,y,w/2-3,1.7,'#9aa7ae')+(h===70? e(50,63,16,15,'#f3313c')+e(50,63,11,10,'white')+p('M42 59l5-2 4 1 5-1 3 1-4 5-1 6-8-1-1-6z','#243646')+e(50,66,4,2.5,'white')+t(50,84,'LECHE','#fff',5):'')+t(50,h<50?80:46,brand,ink,sz,'font-style:italic')+r(x,y+2,w,h-3,shade,3)
}
function bag(a,b,title,ink,size,detail,what='rice'){
 let path='M19 13h62l-3 8q8 33-1 65l4 9H19l4-9q-9-32-1-65z';
 let fill=what==='chips'?e(50,40,21,19,'#ffda43')+p('M23 38l53-10 1 15-54 10z','#ec2227')+[[40,72],[63,66],[55,79]].map(([x,y])=>'<g transform="rotate(-28 '+x+' '+y+')">'+e(x,y,15,8,gold)+e(x,y-2,14,7,'#ffe083')+'</g>').join(''):e(50,68,24,15,'#fff7e2')+Array.from({length:27},(_,i)=>e(31+i*7%38,60+i*11%17,2.5,1,'#e5d5b754')).join('');
 return p(path,a)+r(19,12,62,6,b)+r(19,89,62,6,b)+p('M21 26Q48 17 79 27l-1 19Q50 54 22 46z',b)+fill+t(50,43,title,ink,size,'font-style:italic')+t(50,86,detail,ink,5)+p(path,shade)
}
function bread(x,y,angle){return '<g transform="translate('+x+' '+y+') rotate('+angle+')">'+e(0,0,35,21,gold)+p('M-33 1Q-3-21 31-2Q-1-10-31 4','#b86320')+p('M-32 2Q-1-14 32-2Q-2-6-32 4','#fff1b9')+p('M-24-8Q-8-24 18-13L5-14Q-8-15-24-8','#ffdc82')+'</g>'}
const art=[
 bottle('#35201c','#e32025','#ee1629','white','Coca-Cola',8,'ORIGINAL','font-family:Brush Script MT, cursive;font-weight:bold;font-style:italic'),
 bottle('#ffcd13','#0752ad','#ffdd0a','#0849aa','INCA',10,'K O L A'),
 can('#17349b','#f7faff','GLORIA','#1636a1',9.7).replace('fill="#fff"','fill="#17349b"'),
 bread(59,41,23)+bread(40,64,-28),
 bag('#006538','#e82c28','Costeño','white',10,'SUPERIOR'),
 bottle('#badeeb','#1282dc','#0074bd','white','San Luis',7,'SIN GAS','font-style:italic'),
 bag('#f5940e','#ffcb09',"Lay’s",'white',15,'CLÁSICAS','chips'),
 '<g transform="rotate(-10 50 50)">'+r(8,28,84,47,'#00509f',6)+r(6,28,6,47,'#073d7b')+r(88,28,6,47,'#073d7b')+e(52,51,31,17,'#17acff')+e(50,51,30,15,'#052b62')+t(50,58,'OREO','#fff',18,'font-style:italic')+r(6,28,88,47,shade)+'</g>',
 can('#cb1327','#da1f2f','Primor','white',15,33).replace('y="61"','y="61"'),
 p('M11 53l73-4 9 9-8 27H15z','#839298')+[[27,45],[51,42],[75,45],[27,58],[51,58],[75,58]].map(([x,y])=>e(x,y,12,17,rust)).join('')+p('M8 63l10 2 7 6 9-2 4-9 9 10h8l7-10 8 10 13-3 9-6-7 22H17z','#c2d2d2')+r(14,77,73,6,'#a2b7b6',3),
 bottle('#f5c32e','#ffdf12','#cd051b','#fff','Primor',8,'ACEITE','font-style:italic'),
 '<g transform="rotate(-12 50 50)">'+r(7,28,86,47,'#ee203c',4)+r(4,28,7,47,'#b10021')+r(89,28,7,47,'#b10021')+p('M12 64Q37 36 86 41L88 62 12 68','#fff2b4')+t(49,55,'Soda','#143678',20,'font-style:italic')+t(49,69,'SAN JORGE','white',6)+r(5,28,90,47,shade,3)+'</g>',
 can('#222831','#161c20','M','#9ddd32',25,82).replace('y="46"','y="59"')+t(50,74,'MONSTER','white',6.2),
 p('M49 34Q46 21 40 17l4-4Q53 23 51 34','#694620')+p('M49 28Q55 8 77 13Q73 30 49 28','#61a720')+p('M50 33C10 11 4 65 32 87Q39 92 50 88Q73 98 84 60C92 35 73 20 50 33','url(#red)')+e(31,43,5,8,'#ffffff73'),
 bag('#4f9ada','#1156a3','Azúcar','white',11,'RUBIA'),
 p('M35 17h22v13q25 14 20 52l-4 10H24Q12 37 35 32z','#3b9ee7')+r(34,10,22,12,'#f34536',3)+e(62,43,6,10,'#f1f6fc')+r(24,50,50,31,'white',5)+t(49,70,'Bolívar','#1755aa',10,'font-style:italic')+r(24,32,50,57,shade,10),
 bottle('#f18c21','#f04516','#ff6710','white','Fanta',9,'NARANJA','font-style:italic'),
 bag('#ef5f2a','#df0d24','Nicolini','white',11,'FIDEOS'),
 bread(53,53,22),
 can('#087ccb','#199cda','IDEAL','white',12),
 bag('#cf2523','#861b21','Doritos','white',10,'QUESO','chips'),
 r(14,33,71,55,'#f9fbff',6)+e(49,33,35,10,'#e6eaf0')+e(49,33,12,4,'#b99980')+r(14,33,71,55,shade,6)+t(49,67,'Suave','#1494c5',15,'font-style:italic'),
 bag('#1a4299','#db1530','AVENA','white',10,'CLÁSICA'),
 bottle('#930d63','#085daa','#6d0f79','white','Chicha',8,'MORADA')
];
$('defs').insertAdjacentHTML('beforeend',art.map((s,i)=>'<symbol id="prod'+i+'" viewBox="0 0 100 100">'+s+'</symbol>').join(''));
function productArt(i){return '<svg class="pic" viewBox="0 0 100 100" aria-hidden="true"><use href="#prod'+i+'"/></svg>'}
const labels=[/coca.?cola/,/inca.?kola/,/gloria/,/pan /,/arroz/,/agua/,/papas|lays|lay.s/,/oreo/,/atun/,/huevo/,/aceite/,/galleta/,/monster/,/manzana/,/azucar/,/detergente/,/fanta/,/fideos|tallarin/,/bimbo|pan/,/ideal|leche/,/doritos/,/papel/,/avena/,/chicha/];
function illustrate(p) {
 const text=p.name.normalize('NFD').replace(/[\u0300-\u036f]/g,'').toLowerCase();
 const idx=labels.findIndex(re=>re.test(text));
 if(idx>=0)return productArt(idx);
 const cat=(p.category||'').toLowerCase();
 const icon=/bebida/.test(cat)?'bottle':/lácteo/.test(cat)?'milk':/frut/.test(cat)?'apple':/limp/.test(cat)?'clean':/pan/.test(cat)?'bread':/snack/.test(cat)?'cookie':'basket';
 return ic(icon).replace('class="ico"','class="pic generic"');
}
Object.assign(window,{ic,mark,illustrate});
})();