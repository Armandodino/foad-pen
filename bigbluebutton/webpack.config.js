const path = require('path');
module.exports = {
  entry: './src/index.tsx',
  output: { filename: 'UjlogSuiviClasse.js', library: 'UjlogSuiviClasse', libraryTarget: 'umd', publicPath: '/', globalObject: 'this', path: path.resolve(__dirname, 'dist') },
  module: { rules: [{ test: /\.tsx?$/, use: 'ts-loader', exclude: /node_modules/ }] },
  resolve: { extensions: ['.tsx', '.ts', '.js'], alias: process.env.FAUX_SDK ? { 'bigbluebutton-html-plugin-sdk': path.resolve(__dirname, 'essai/faux-sdk.ts') } : {} },
  performance: { hints: false },
};
