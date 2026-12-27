// Run only against a local in-memory demo server; never production.
import assert from 'node:assert/strict';
const base=process.env.BASE||'http://127.0.0.1:5236';if(!['127.0.0.1','localhost','::1'].includes(new URL(base).hostname)) throw Error('local server only');
async function call(method,path,body,token){const r=await fetch(base+path,{method,headers:{...(body===undefined?{}:{'content-type':'application/json'}),...(token?{authorization:`Bearer ${token}`}:{})},body:body===undefined?undefined:JSON.stringify(body)});let text=await r.text(), data;try{data=JSON.parse(text)}catch{data=text}return {status:r.status,data}}
function status(r,expected,where){assert.equal(r.status,expected,where+': '+JSON.stringify(r.data));}
const bad='0912abc3456789'; const n=String(Date.now()).slice(-7); const trainingMobile='0935'+n; const customerEmail='phone-'+n+'@example.com';
let r=await call('POST','/api/v1/auth/login',{identifier:'admin@northwindsoft.example',password:'Password123!'});status(r,200,'admin login');const token=r.data.token;
const contact={name:'مریم رضایی',email:'phone-test@example.com',topic:'مشاوره',message:'متن درخواست آزمایشی برای بررسی اعتبار شماره تماس'};
for(const phone of ['123',bad,'+12025550100','@contact']){r=await call('POST','/api/v1/contact',{...contact,phone});status(r,400,'contact invalid '+phone)}
r=await call('POST','/api/v1/contact',{...contact,phone:'۰۲۱-۹۱۰۰۰۰۰۰'});status(r,201,'contact landline');assert.equal(r.data.phone,'02191000000');
r=await call('POST','/api/v1/contact',{...contact,phone:''});status(r,201,'optional contact');
for(const phone of ['02191000000',bad,'123']){r=await call('POST','/api/v1/demo-requests',{...contact,phone});status(r,400,'demo mobile '+phone)}
r=await call('POST','/api/v1/demo-requests',{...contact,phone:'+۹۸۹۱۲۳۴۵۶۷۸۹'});status(r,201,'demo valid');assert.equal(r.data.phone,'09123456789');
const training={fullName:'مریم رضایی',phone:'',topic:'حسابداری',participants:1};
for(const phone of ['02191000000',bad,'123']){r=await call('POST','/api/v1/training-requests',{...training,phone});status(r,400,'training invalid '+phone)}
r=await call('POST','/api/v1/training-requests',{...training,phone:trainingMobile.replace(/[0-9]/g,d=>'۰۱۲۳۴۵۶۷۸۹'[Number(d)])});status(r,201,'training valid');assert.equal(r.data.phone,trainingMobile);
r=await call('POST','/api/v1/training-requests',{...training,phone:'+98'+trainingMobile.slice(1)});status(r,422,'normalized duplicate');
for(const identifier of ['0912abc3456789','09१२३४५६७८९']){r=await call('POST','/api/v1/auth/login',{identifier,password:'Password123!'});status(r,400,'login malformed mobile');}
r=await call('POST','/api/v1/checkout',{sessionKey:'phone-test-session',billingName:'مریم رضایی',billingEmail:'billing@example.com',billingMobile:bad});status(r,400,'checkout invalid mobile');
for(const path of ['/api/v1/auth/mobile/request','/api/v1/auth/mobile/verify']){r=await call('POST',path,{phone:bad,code:'123456'});status(r,400,path)}
r=await call('POST','/api/v1/admin/customers',{fullName:'مشتری تستی',email:customerEmail,password:'Password123!',phone:bad},token);status(r,400,'admin create invalid');
r=await call('POST','/api/v1/admin/customers',{fullName:'مشتری تستی',email:customerEmail,password:'Password123!',phone:'۰۲۱-۹۱۰۰۰۰۰۰'},token);status(r,201,'admin create landline');assert.equal(r.data.phone,'02191000000');const customer=r.data.id;
r=await call('PUT',`/api/v1/admin/customers/${customer}`,{fullName:'مشتری تستی',role:'Customer',locked:false,phone:bad},token);status(r,400,'admin edit invalid');
r=await call('PUT',`/api/v1/admin/customers/${customer}`,{fullName:'مشتری تستی',role:'Customer',locked:false,phone:'+۹۸۹۱۲۳۴۵۶۷۸۰'},token);status(r,200,'admin edit valid');assert.equal(r.data.phone,'09123456780');
r=await call('PUT',`/api/v1/admin/customers/${customer}`,{fullName:'مشتری تستی',role:'Customer',locked:false},token);status(r,200,'admin edit no phone');assert.equal(r.data.phone,'09123456780');
r=await call('POST','/api/v1/auth/login',{identifier:customerEmail,password:'Password123!'});status(r,200,'customer login');const customerToken=r.data.token;
r=await call('PUT','/api/v1/account/me',{fullName:'مشتری تستی',phone:bad},customerToken);status(r,400,'profile invalid');
r=await call('PUT','/api/v1/account/me',{fullName:'مشتری تستی',phone:'02191000000'},customerToken);status(r,400,'profile landline');
r=await call('PUT','/api/v1/account/me',{fullName:'مشتری تستی',phone:'۰۹۱۲۳۴۵۶۷۸۱'},customerToken);status(r,200,'profile mobile');assert.equal(r.data.phone,'09123456781');
r=await call('POST','/api/v1/installations',{productId:'11111111-1111-1111-1111-111111111111',method:'Online',phone:'@contact'},customerToken);status(r,400,'installation messenger rejected');
const verifiedPhone='0990'+n;
r=await call('POST','/api/v1/auth/mobile/request',{phone:verifiedPhone});status(r,200,'verified OTP request');assert.ok(r.data.devCode,'only development stub should expose a code');
r=await call('POST','/api/v1/auth/mobile/verify',{phone:verifiedPhone,code:r.data.devCode});status(r,200,'verified OTP');const verifiedId=r.data.user.id,verifiedToken=r.data.token;
r=await call('PUT',`/api/v1/admin/customers/${verifiedId}`,{fullName:'کاربر',role:'Customer',locked:false,phone:'09121112233'},token);status(r,400,'admin cannot replace verified mobile');
r=await call('PUT','/api/v1/account/me',{fullName:'کاربر',phone:'09121112233'},verifiedToken);status(r,400,'profile cannot replace verified mobile');
r=await call('PUT',`/api/v1/admin/customers/${verifiedId}`,{fullName:'کاربر',role:'Customer',locked:false,phone:verifiedPhone},token);status(r,200,'unchanged verified mobile is allowed');
r=await call('GET','/api/v1/admin/customers?role=Customer&search=casey.demo%40example.com&pageSize=20',undefined,token);status(r,200,'customer lookup');const seeded=r.data.items.find(x=>x.email==='casey.demo@example.com');assert.ok(seeded);
r=await call('GET',`/api/v1/admin/customers/${seeded.id}/installable-products`,undefined,token);status(r,200,'eligible installation');const eligible=r.data.find(x=>!['Pending','Scheduled','InProgress'].includes(x.lastRequestStatus));assert.ok(eligible,'eligible product');
r=await call('POST',`/api/v1/admin/customers/${seeded.id}/installations`,{productId:eligible.productId,method:'Online',phone:'@contact'},token);status(r,400,'admin installation rejects messenger');
r=await call('POST',`/api/v1/admin/customers/${seeded.id}/installations`,{productId:eligible.productId,method:'Online',phone:'۰۲۱-۹۱۰۰۰۰۰۰'},token);status(r,201,'admin installation accepts landline');assert.equal(r.data.phone,'02191000000');
r=await call('GET','/api/v1/settings');status(r,200,'settings get');const settings=r.data;
r=await call('PUT','/api/v1/admin/settings',{...settings,supportPhone:bad},token);status(r,400,'settings support invalid');
r=await call('PUT','/api/v1/admin/settings',{...settings,supportPhone:'۰۲۱-۹۱۰۰۰۰۰۰',agencies:[{city:'تهران',name:'نمایندگی',phone:'@abc',services:[]}]},token);status(r,400,'settings agency invalid');
r=await call('PUT','/api/v1/admin/settings',{...settings,supportPhone:'۰۲۱-۹۱۰۰۰۰۰۰',agencies:[{city:'تهران',name:'نمایندگی',phone:'۰۳۱-۳۶۲۰۰۰۰۰',services:[]}]},token);status(r,200,'settings valid');assert.equal(r.data.supportPhone,'02191000000');
r=await call('PUT','/api/v1/admin/sms/settings',{enabled:false,senderNumber:'2000660110',adminNumber:bad},token);status(r,400,'sms admin invalid');
r=await call('PUT','/api/v1/admin/sms/settings',{enabled:false,senderNumber:'2000660110',adminNumber:'۰۹۱۲۳۴۵۶۷۸۹'},token);status(r,200,'sms admin valid');assert.equal(r.data.adminNumber,'09123456789');assert.equal(r.data.senderNumber,'2000660110');
console.log('PASS: API contact, demo, training, registration, customer, profile, installation, site/agency/SMS settings; optional, mobile, landline and normalization');
