// Local packaging only. Preserve upstream QRCode's module boundaries and license.
const fs = require('node:fs')
const path = require('node:path')
const read = relative => fs.readFileSync(path.join(__dirname, 'qr', relative), 'utf8')
const keys = ['index','QR8bitByte','QRBitBuffer','QRErrorCorrectLevel','QRMaskPattern',
              'QRMath','QRMode','QRPolynomial','QRRSBlock','QRUtil']
exports.stage = ({put}) => {
 const sources=keys.map(k=>JSON.stringify('./'+k)+':function(module,exports,require){\n'+read('QRCode/'+k+'.js')+'\n}')
 const script=[
  '/* QRCode for JavaScript, Copyright (c) 2009 Kazuhiko Arase. MIT license in licenses/invitation-qr.txt. */',
  '(function(link){',
  'if(!/^https:\\/\\/xuanjunai\\.xin\\/customer\\/center\\/#invite=xj-[0-9a-f]{16}$/.test(link))return null;',
  'var sources={'+sources.join(',\n')+'},cache=Object.create(null);',
  'function require(k){if(cache[k])return cache[k].exports;',
  'if(!Object.prototype.hasOwnProperty.call(sources,k))throw Error("Unknown module");',
  'var mod=cache[k]={exports:{}};sources[k](mod,mod.exports,require);return mod.exports;}',
  "var QR=require('./index'),qr=new QR(-1,require('./QRErrorCorrectLevel').M);",
  'qr.addData(link);qr.make();var size=qr.getModuleCount(),bits="";',
  'for(var row=0;row<size;row++)for(var col=0;col<size;col++)bits+=qr.isDark(row,col)?"1":"0";',
  'return bits;})'
 ].join('\n')
 put('assets/invitation-qr.js',script)
 put('assets/licenses/invitation-qr.txt',read('LICENSE.QRCode')+'\n'+read('LICENSE.qrcode-terminal'))
}
