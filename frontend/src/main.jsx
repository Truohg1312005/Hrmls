import React from "react";
import ReactDOM from "react-dom/client";
import { BrowserRouter } from "react-router-dom";
import { ConfigProvider } from "antd";
import viVN from "antd/locale/vi_VN";
import "antd/dist/reset.css";
import App from "./App.jsx";
import { AuthProvider } from "./auth.jsx";


// trong phần render:
<ConfigProvider theme={{ token: { colorPrimary: '#0067b8', borderRadius: 8 } }}>
  <App />
</ConfigProvider>
ReactDOM.createRoot(document.getElementById("root")).render(
  <React.StrictMode>
    <ConfigProvider locale={viVN}>
      <BrowserRouter>
        <AuthProvider>
          <App />
        </AuthProvider>
      </BrowserRouter>
    </ConfigProvider>
  </React.StrictMode>
);
