import * as React from 'react';
import * as ReactDOM from 'react-dom/client';
import Suivi from './Suivi';

const uuid = document.currentScript?.getAttribute('uuid') || 'root';
const el = document.getElementById(uuid);
if (el) ReactDOM.createRoot(el).render(<Suivi uuid={uuid} />);
