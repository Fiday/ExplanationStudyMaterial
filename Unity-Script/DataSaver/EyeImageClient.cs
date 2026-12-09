// -----------------------------------------------------------------------
// Copyright (C) 2019-2025, EyeLogic GmbH
//
// Permission is hereby granted, free of charge, to any person or
// organization obtaining a copy of the software and accompanying
// documentation covered by this license (the "Software") to use,
// reproduce, display, distribute, execute, and transmit the Software,
// and to prepare derivative works of the Software, and to permit
// third-parties to whom the Software is furnished to do so.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE, TITLE AND
// NON-INFRINGEMENT. IN NO EVENT SHALL THE COPYRIGHT HOLDERS OR ANYONE
// DISTRIBUTING THE SOFTWARE BE LIABLE FOR ANY DAMAGES OR OTHER
// LIABILITY, WHETHER IN CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT
// OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
// THE SOFTWARE.
// -----------------------------------------------------------------------

using System;
using eyelogic;
using UnityEngine;

namespace DataSaver
{
    public class EyeImageClient
    {
        /** EyeLogic API object */
        public ELCsApi m_api;

        // save newset sample in cicular buffer
        public GazeSample LastGazeSample { get; private set; } = new();

        public EyeTracking eyeTracking;


        public bool Run()
        {
            try
            {
                // initialize API
                Debug.Log("initialize EyeLogic API...");
                m_api = new ELCsApi("C# Client");
                Debug.Log("    ... done");

                // register events
                m_api.OnDeviceEvent += OnDeviceEvent;
                m_api.OnGazeSample += eyeTracking.OnGazeSample;


                // connect to EyeLogic Server
                Debug.Log("establish connection to server");
                m_api.connect();
                Debug.Log("    ... done, connected");

                // check if a device is connected
                ELCsApi.DeviceConfig deviceConfig = m_api.getDeviceConfig();
                if (deviceConfig == null)
                {
                    Debug.Log("no device connected - exiting");
                    m_api.disconnect();
                    m_api.destroy();
                    return false;
                }

                Debug.Log("device found, name: " + deviceConfig.deviceName);
                Debug.Log("serial: " + deviceConfig.formatDeviceSerial());
                Debug.Log("branded name: " + deviceConfig.brandedName);
                if (deviceConfig.isDemoDevice)
                {
                    Debug.Log(
                        "This is a DEMO unit for demonstration purposes only, not for sale.");
                }

                // check screen
                ELCsApi.ScreenConfig screenConfig = m_api.getActiveScreen();
                if (screenConfig == null)
                {
                    Debug.Log("no screen found - exiting");
                    m_api.disconnect();
                    m_api.destroy();
                    return false;
                }

                Debug.Log("screen found, resolution:" +
                          screenConfig.resolutionX + " x" +
                          screenConfig.resolutionY + " y");

                // start tracking
                Debug.Log("start tracking with default framerate");
                m_api.requestTracking(0);
                Debug.Log("    ... done");


                // perform calibration
                Debug.Log("start default calibration");
                m_api.calibrate(0);
                Debug.Log("    ... success");

                // notify callback method that calibration has finished
                // waiting for first GazeSample
                /*lock (m_gazeSampleMutex)
                {
                    m_doCountGazeSamples = true;
                    Debug.Log("waiting for first incoming GazeSample");
                    System.Threading.Monitor.Wait(m_gazeSampleMutex); // wait for notification
                    // from other thread
                    Debug.Log("    ... received");
                }*/

                // wait some time and collect gaze samples


                /*System.Threading.Thread.Sleep(5000);
                lock (m_gazeSampleMutex)
                {
                    m_doCountGazeSamples = false;
                    Debug.Log("    ... done, incoming GazeSamples: " +
                              m_numReceivedGazeSamples);
                }*/
            }
            catch (ELException e)
            {
                Debug.Log(e + " (error ID: " + e.Error + ")");
                if (m_api != null)
                {
                    m_api.disconnect();
                    m_api.destroy();
                }
            }

            return true;
        }

        /** event callback - this method is called on EyeLogic events */
        private void OnDeviceEvent(DeviceEventType e)
        {
            switch (e)
            {
                case DeviceEventType.SCREEN_CHANGED:
                    Debug.Log("event: screen changed");
                    ELCsApi.ScreenConfig screenConfig = m_api?.getActiveScreen();
                    if (screenConfig != null)
                    {
                        Debug.Log("    resolution of new screen: (" +
                                  screenConfig.resolutionX + "," +
                                  screenConfig.resolutionY + ")"
                        );
                    }

                    break;
                case DeviceEventType.CONNECTION_CLOSED:
                    Debug.Log("event: connection to server closed");
                    break;
                case DeviceEventType.DEVICE_CONNECTED:
                    Debug.Log("event: new device has connected");
                    if (m_api != null)
                    {
                        ELCsApi.DeviceConfig deviceConfig = m_api.getDeviceConfig();
                        if (deviceConfig != null)
                        {
                            Debug.Log("    serial of new device: " +
                                      deviceConfig.formatDeviceSerial());
                        }
                    }

                    break;
                case DeviceEventType.DEVICE_DISCONNECTED:
                    Debug.Log("event: device has disconnected");
                    break;
                case DeviceEventType.TRACKING_STOPPED:
                    Debug.Log("event: tracking has stopped");
                    break;
            }
        }

        public void Stop()
        {
            if (m_api != null)
            {
                try
                {
                    m_api.OnDeviceEvent -= OnDeviceEvent;
                    m_api.OnGazeSample -= eyeTracking.OnGazeSample;
                    Debug.Log("stop tracking");
                    m_api.unrequestTracking();
                    Debug.Log("    ... done");

                    Debug.Log("disconnect from server");
                    m_api.disconnect();
                    Debug.Log("    ... done");

                    m_api.destroy();
                    m_api = null;
                }
                catch (ELException e)
                {
                    Debug.Log(e + " (error ID: " + e.Error + ")");
                }
            }
        }
    }
}