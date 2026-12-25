import {mathjax} from 'mathjax-full/js/mathjax.js';
import {TeX} from 'mathjax-full/js/input/tex.js';
import {SVG} from 'mathjax-full/js/output/svg.js';
import {liteAdaptor} from 'mathjax-full/js/adaptors/liteAdaptor.js';
import {RegisterHTMLHandler} from 'mathjax-full/js/handlers/html.js';
import 'mathjax-full/js/input/tex/ams/AmsConfiguration.js';
import 'mathjax-full/js/input/tex/unicode/UnicodeConfiguration.js';
import 'mathjax-full/js/input/tex/textmacros/TextMacrosConfiguration.js';
const a=liteAdaptor(); RegisterHTMLHandler(a);
const jax=new TeX({packages:['base','ams','textmacros'],formatError:(j,e)=>{throw e}});
const doc=mathjax.document('',{InputJax:jax,OutputJax:new SVG({fontCache:'none',mtextInheritFont:false})});
// renvoie "largeurEx|hauteurEx|svg", ou "!message" si la formule est incorrecte
const AC={'\u0301':"\\'",'\u0300':'\\`','\u0302':'\\^','\u0308':'\\"'};
const texte=t=>t.replace(/\\text\{([^{}]*)\}/g,(m,x)=>'\\text{'+x.normalize('NFD').replace(/([A-Za-z])([\u0300\u0301\u0302\u0308])/g,(q,l,a)=>AC[a]+'{'+l+'}').normalize('NFC')+'}');
globalThis.formule=(tex,couleur)=>{try{tex=texte(tex);const n=doc.convert(tex.replace(/(\d),(\d)/g,'$1{,}$2'),{display:true,em:16,ex:8,containerWidth:1e5});let s=a.innerHTML(n);if(/data-mjx-error/.test(s))return '!Formule incorrecte';const w=parseFloat(/width="([\d.]+)ex"/.exec(s)[1]),h=parseFloat(/height="([\d.]+)ex"/.exec(s)[1]);s=s.replace(/<path data-c="2035" d="[^"]*"/g,'<path transform="translate(-112,-504)" d="M106 655Q106 671 119 685T150 699Q166 699 177 688Q190 671 222 629T275 561T295 533T282 519L267 505L196 563Q119 626 113 634Q106 643 106 655Z"');s=s.replace(/currentColor/g,couleur).replace(/ style="[^"]*"/,'').replace(/ role="img"| focusable="false"/g,'').replace(/width="[\d.]+ex"/,`width="${w*20}"`).replace(/height="[\d.]+ex"/,`height="${h*20}"`);return w+'|'+h+'|'+s}catch(e){return '!'+(e.message||e)}};
