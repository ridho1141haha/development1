const fs=require('node:fs'),path=require('node:path');
let html=fs.readFileSync(path.join(__dirname,'index.html'),'utf8');
for(const file of ['combat.js','view.js','app.js'])html=html.replace(`<script src="${file}"></script>`,()=>'<script>\n'+fs.readFileSync(path.join(__dirname,file),'utf8')+'\n</script>');
const target=process.argv[2]||path.join(__dirname,'standalone.html');fs.writeFileSync(target,html);console.log(target);
