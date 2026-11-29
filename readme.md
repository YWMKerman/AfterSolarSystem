# ***After Solar System***

_“每当我找不到存在的意义，每当我迷失在黑夜里，夜空中最亮的星，请照耀我前行”_

_<p align="right">- 《夜空中最亮的星》 </p>_

![ASS](https://github.com/YWMKerman/AfterSolarSystem/assets/78585019/4296f77e-ea1f-4f89-b50a-a8101aedf2b7)


***
# ***Introduction***

  `AfterSolarSystem` (`ASS` for short) This is a KSP plugin that allows you to witness the last glorious moment of the sun in a parallel montage method, and also a fan work of `RealSolarSystem` and `BeforeSolarSystem`.

  In the timeline of `AfterSolarSystem`, the sun has just left the Subgiant stage and enters the red giant stage, At this time, Jupiter has entered the habitable zone. There are four Galilean moons around Jupiter, three of which are covered with thick ice. But now the sun has changed everything here.  But unfortunately, Europa's mass is too small, and it cannot firmly absorb those gases. Therefore, Europa's atmosphere quickly became extremely thin due to the solar wind, and it became a hot and a wet world; and a little further Ganymede, because the evaporation of ice and liquid water has also made its atmosphere thicker, Ganymede has therefore formed a small greenhouse world; and the farther away Callisto, everything seems to be just right, with Pleasant temperatures, and liquid water Oceans, Lake...    
However, The journey does not stop at the Galilean satellites. Farther away from the solar system, Titan, once known as the most Earth-like Moon in the solar system, is also undergoing earth-shaking changes under the influence of the sun. As the temperature rises, the evaporation of methane and the intensification of weather activities gradually sow the seeds of life there...

Although you feel that you have traveled far, the influence of the sun goes far beyond this. In the more distant borders of the solar system, where the sun cannot shine, beyond the orbit of Neptune, there are many TNOs (Trans-Neptunian Objects). For a long time, there have been many solid gases on the surface of those TNOs, and now they are slowly sublimating into the atmosphere, which seems to add a touch of vitality to the distant and dark world...

The four rocky planets in the On the other hand solar system are now heading towards hell. The Earth, once our home, has become a scorching hot world as its oceans boil and evaporate under the influence of the sun and its atmosphere disappears. As for Mars, which is a little further away, although the last humans still reside here at this moment, the environment on Mars gradually becomes harsh: the oceans begin to approach the boiling point and the temperature soars. It won't be long before it will become hell.All humans residing on Mars will be forced to leave Mars and go to Titan. However, going to Titan is not the best option, because there are only less than 100 million years of worlds left for us there, so leaving the solar system is the best option.

***Let's take action.***

## ***Advantages Compared to RealSolorSystem***
![Uranus_island](https://github.com/user-attachments/assets/c01a3aa0-a3d2-47c7-8da4-c999a106c4eb)

AfterSolarSystem attempts to recreate the solar system's early red giant phase as closely as possible, and allows users to enable or disable sci-fi scenarios in    "***Settings.cfg***"   These include allowing you to dive into the core of an ice giant like Neptune, hypothesize that the Sun has captured a super-Earth, explore the distant ninth planet, and more.  In addition to these, you can also visit the ruins and huge vegetation on Titan, or move your space center to the satellites of these gas planets, such as Callisto, Titan.    Of course, by default, the game will start from Mars, which is already habitable.


ASS ensures the minimum occupation of system resources by allocating resources as reasonably as possible, while showing the most powerful visual effects to the greatest extent possible so as to reach at least the level of RealSolarSystem+RVE，So, how does it optimize your system resource usage?

1. The texture resolution is customized for each celestial body depending on the specific characteristics of the planet.
2. The features on the planetary surface are compressed to the maximum extent without affecting the visual effect.
3. Most unnecessary collision boxes are turned off to further optimize performance.
4. The cloud shadows will be turned off and the cloud sampling rate will be made lower if you have `StockVolumetricClouds` or `EnvironmentalVisualEnhancements` installed.
5. ASS avoids loading invisible celestial bodies by adopting the `OnDemand` loading method.

ASS balances performance and visual effects so that low-performance computers can run it smoothly.

***

# ***Compatibility***
<img width="1904" height="803" alt="Titan" src="https://github.com/user-attachments/assets/d3b7a85d-28a9-4f64-883e-fab6d4e65301" />

### ***AfterSolarSystem is compatible with (or provides support for) the following mods***

- Scatterer
- EnvironmentalVisualEnhancements
- Distant Object Enhancement
- Parallax Continued 
- PlanetShine
- Sigma Replacements (Skybox)

- KerbalKonstructs
- FerramAerospaceResearch
- Principia
- Kerbalism

### ***AfterSolarSystem is not compatible with the following mods***
- External visual mods (RVE, RSSVE, EVO, etc.)
- External planet mods (RealSolarSystem, AfterKerbin, BeyondHome, etc.)

## ***Hardware requirements***

I used i9-9900KF + 16GB RAM + GTX1060(6GB) to make and run my mod.  

But I suggest that your hardware environment needs to meet the following requirements:

- ***CPU has at least 2 cores and 4 threads.***
- ***At least 8-16GB or more RAM***
- ***Have a graphics card with at least 1-2GB VRAM.***


***

#  ***Installation***
![main](https://github.com/user-attachments/assets/a5dae1f4-402a-4fef-afb6-33d50d8e2b43)
### ***Requirements***
- [AfterSolarSystem](https://github.com/YWMKerman/AfterSolarSystem/releases)
- [AfterSolarSystem-Textures](https://github.com/YWMKerman/AfterSolarSystem/releases)
- [Kopernicus](https://github.com/Kopernicus/Kopernicus/releases)
- [Better Heightmap Algorithm](https://github.com/pkmniako/Kopernicus_VertexMitchellNetravaliHeightMap/releases)
- [KSPCommunityFixes](https://github.com/KSPModdingLibs/KSPCommunityFixes/releases)
- [AdvancedPQSTools](https://github.com/CharonSSS/AdvancedPQSTools/releases/tag/v1.2)

**↑ Download the files above and unzip them, then copy them into [KSP_Root]/GameData**

#### ***before opening the game:***
- If you installed [Principia](https://github.com/mockingbirdnest/Principia), you must ***DELETE*** the file named "*initial_state_jd_2433282_500000000*" !!! It is located in "GameData/Principia/real_solar_system"

#### ***In-game settings***

- *Upon starting the game ***MUST*** go to settings and Enable terrain scatters and turn the density up to 100% for key features of the mod to work!*

***

# ***Contact or learn more***
![Venus](https://github.com/user-attachments/assets/c6bd1816-c96a-423e-b975-3a63df90e46d)
## ***Questions and Answers***

### **Q: Isn’t the Sun’s lifetime about 10 billion years? Why does AfterSolarSystem start at around 6.1 billion years in the future?**

A: The often-quoted “10 billion year lifetime” refers only to the Sun’s main-sequence phase, when it steadily fuses hydrogen into helium. After this, the Sun enters new evolutionary stages—subgiant, red giant, and asymptotic giant branch (AGB)—before finally becoming a white dwarf. These later phases together last only a fraction of the Sun’s total lifetime, but they are also the most dramatic and transformative.

In AfterSolarSystem, the setting begins roughly 6.1 billion years in the future, when the Sun has just left the subgiant phase and entered the early red giant phase. This provides a balance between realism and gameplay: the inner planets are already scorched, while icy moons and dwarf planets become more dynamic, but the Sun has not yet reached its extreme AGB stage that would make the game unplayable



### **Q: Why does the Sun look so small in the AfterSolarSystem mod? Shouldn’t its radius expand to Earth’s orbit at the end of its life?**
 
   A: In reality, the Sun will eventually expand to a radius of about 1 AU during the AGB phase before contracting into a white dwarf. I actually considered implementing this in the 2020 pilot version of ASS, but it turned out to be impractical for several reasons:
	
 -	Gameplay balance – With the Sun’s radius set to 1 AU, the habitable zone would shift far beyond Pluto. Combined with the Sun losing about 45–50% of its mass, Neptune’s orbital period would stretch to over 550 years. Progression would become extremely slow, and unless players were using mods like KSPIE, normal gameplay would be nearly impossible.

- Heat mechanics in KSP – The game calculates heat relative to the star’s surface, not its center. This means that at 1.5 AU you could already encounter absurdly high temperatures—sometimes hotter than a real star’s core. In practice, this makes reaching inner-system bodies like Earth, Mars, or Ceres impossible without cheating, and even stock scientific instruments would fail under those conditions. Timewarp also causes unrealistic heat spikes, making the issue worse.

 -	Rendering issues – Kopernicus unloads objects beyond ~70–80 AU. With a main-sequence star, this isn’t a problem since the Sun is small and dim from that distance. But if the Sun were 1 AU in size, its disk would still appear huge and bright, yet Kopernicus would remove it from the sky. Meanwhile, Scatterer’s lighting and sunflare effects would remain, creating a very strange visual mismatch.
- Scientific plausibility vs. fun – A 1 AU red giant would also strip away the ice and atmospheres of most outer moons and dwarf planets, leaving almost everything as bare rock or lava worlds. That might be realistic, but it would also make the game visually monotonous and less engaging.

For these reasons, ASS focuses on an earlier red giant phase, just after the Sun has left the subgiant stage. At this point, Mercury, Venus, and Earth can still show lava on their surfaces, while icy moons such as Europa, Ganymede, and Titan can melt into vast liquid oceans. Even some TNOs would display dramatic new environments. This stage offers both scientific plausibility and creative variety, which I believe makes for a much more enjoyable game.
   

## ***Contact Details***

- [Twitter（X）](https://x.com/SkySnow_01)
- [Youtube](https://www.youtube.com/channel/UClSVMjhtlH6gieyetSRkRbg)
- [Bilibili](https://space.bilibili.com/443343766)  
- Mail ： YWMKerman@gmail.com

  _(If you are bored, feel free to chat with me between 0:00 -15:00 UTC)_

## ***About Me***

   Hey everyone, first of all, thank you very much for reading this text, even though you may not have downloaded our Mod.  I am the earliest author of AfterSolarSystem Mod. My Chinese name is "Xuewen Chen". This is the name I gave to my friend NewoEther. I like it very much. I am from Foshan City, Guangdong Province, China. Of course, you can also assume that I am from Guangzhou City.  Because I really like taking the subway to Guangzhou.    But I was born in an unhappy family, a family full of feudalism, such as patriarchy, preference for sons over daughters, family disputes, selfishness and other issues. 
I was born on October 24, 2003. At birth, I was assigned the gender assigned male. But then when I entered the first grade of elementary school, I discovered that I did not belong to this assigned gender. But at that time, I did not actively come out to my family. But since then, I know that I am a MtF, It has been like this until now. Later, as I grew up, I found that my father and mother were selfish. My father was used to the patriarchal system in the family. He believed that women should serve men humbly. He always valued boys over girls and was afraid that I would have feminine tendencies. In the past, he tried not to allow me to have long hair and tried to make me have a buzz cut. He also deliberately uglified me. For example, during elementary and junior high school, he deliberately asked me to wear shabby clothes when I went out, as if this would allow others to see that I was a man no matter how far away I was. He seemed to think that this would give my family face (Chinese traditional culture values ​​boys over girls). But later, as I grew up, I refused. The most extreme incident in my memory happened in November 2023. At that time, my father asked me to cut my hair short because a stranger said that my hair was long, otherwise he would not be allowed to go home. He didn't care that my mental health had been much worse before that, and he didn't care whether I was happy or not...   When I was in elementary school, junior high school, and vocational school, I suffered humiliation almost every day. They insulted me because I was black, a primary school student, etc. This was because all this came from my parents’ upbringing logic. They thought that I was still very young at that time and didn’t need to I have my own phone number and personal social media account, and I don't have my own mobile communication device, but this makes me completely an alien. They always say that you should hang out with your classmates more, but if you don’t have a mobile phone or a social media account, how will you contact your classmates? Is it possible that in the 21st century, you still write letters to contact classmates in the same city? Whenever the school organizes outings, the classmates around me all bring their mobile phones to take photos and share them, but I am the only one who walks in the scenic spot with nothing. When I graduated, my personal contact information was completely blank. In such an environment, my inferiority complex became more and more serious, I became more and more uncomfortable, my studies began to deteriorate, and I began to become useless.

Especially after I went to vocational school, my mental health deteriorated drastically and I suffered from severe depression and anxiety. At that time, I did not do well in the high school entrance examination. They forced me to enroll in a cheap and extremely remote school, telling me to earn money for further education. That was the beginning of the worst four years of my life. I was enrolled in an automation major. This major was forcibly chosen by my father because he felt that I, as a boy, should study this because my father was also in this field (other than that, it saves money). ? ) But they didn’t understand it carefully before signing up for this major. For example, I suffer from color deficiency and cannot distinguish between yellow and green. This drawback will prevent me from pursuing this major. In addition, mathematics is my worst subject. My father blindly chose this major without understanding my various drawbacks, instead of choosing an art major based on my interests, such as painting, design, etc. (It may also be that they think painting costs money, which does not meet their premise of wanting me to grow up at the lowest cost). After arriving at the school, I was upset after only one week of classes because the school was very bad, with campus violence, students smoking, drinking, pornography, and gambling. The police came 2-3 times a month on average. In addition, the quality of the students was low. During my first week at this school, I encountered a lot of people verbally and physically attacking me, calling me a nigger. When I got home, I told them in a sad tone that I wanted to change my major or change schools (they seemed to reject my request on the grounds that they couldn’t spoil their children, and they even scolded me and made me cry). But at that time, changing majors was free, and they were unwilling to do so. Their strategy was to delay and try to dilute the problem with time, but unfortunately this could not be done. I suffered humiliation almost every day after that. My mental condition has deteriorated greatly over the past 4 years. But at the same time, I met a friend on the Internet, he is a cisgender male Muna, from our online communication, I learned that he lives in a happy family with the care and love of his family. Rather than being like my mother who only cared about my physical health, I cared about my mental health. In October 2022, I officially started making my AfterSolarSysyem Mod, until now.

My family’s upbringing gave me low self-esteem, pessimism, and fear of making friends. But in 2023, the appearance of a friend changed everything. She is "Yuhan". After meeting her, I learned to open my heart, made many friends, got more space to talk, and got to know more LGBT groups. We also met in Shenzhen together. But at the same time, my mental health was still deteriorating rapidly, and by July and August of 2023. By July and August 2023, I took the initiative to spend nearly 3,000 RMB to invite my mother to the psychiatric department to see a doctor with me. But unfortunately, within a few days, my mother's mind returned to its original state. She only cared about my body and not my mental health. But what I needed most was the care of my mental health. In early October 2023, I was approached by the police for purchasing chemical agents to attempt suicide. When they learned about this, they were not concerned about me at first, but whether there was a record of me or them, and whether it would affect our future lives, lol...

In December 2023, I admit that I was selfish and went to another city to live for half a month without contacting them, but I wanted to restore my mental health more. When I was with them, they only cared about benefits and money, and physical health... Although this made them very worried.   When they found out I was in Chengdu, I had guessed that the first question they would ask was, "Do I not have to go to work?" (In fact, I have more things to hide from them. During that period in 2023, the property management company I first worked for said that my hair was too long and I could not pass the probation period, so I was forced to leave. But later, I even saw employees who dyed their hair or permed their hair. After that, I worked in other companies for about half a month to a month, but later they all said that I was not suitable and were forced to leave.) Until now, I have been doing some simple part-time jobs. For me, being in a closed and noisy place or doing high-intensity physical work all day long is almost unbearable. During the Spring Festival in 2024, my mother told all my relatives that I was depressed, crazy and cutting my hands at home. (That’s the tone that deliberately mocks me)

What's more selfish about my parents is that in 2010, my parents kicked my grandparents out of the house and asked them to buy a new house. Later in 2015, after my grandfather passed away, my grandma lived alone in a house without anyone to accompany her. She was already 80 years old, and my father only came to see her 3-4 times a month. In addition to my father, I was the only one who came back to see her after my part-time job every day. After my grandfather passed away, my mother even hoped that my grandma would die with him... Now, my father and my mother have been sleeping separately, and my grandma lives alone in a house.
In fact, my father, my grandma, and even my grandfather are selfish people, and their brains have been invaded by patriarchal culture.…..

That's all you know about me. If you think I'm a loser and need to criticize me, I will listen patiently. I'm very lonely now, with no one to accompany me. If you are willing, you are welcome to chat with me. Welcome to become best friends or even lovers with me. If you are willing, you are welcome to provide me with some financial support. I will be very grateful to you.

 # ***Help and Support***
 ![Help](https://github.com/YWMKerman/AfterSolarSystem/assets/78585019/937b6677-8614-469b-bc6c-5663ff3690ab)
 _If you recognize my work, or you are willing to provide me with some financial support, you are welcome to scan the QR code below and donate through WeChat Pay or Alipay.  Thank you～_



























